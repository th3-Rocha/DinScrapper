using System.Diagnostics;
using System.Text.RegularExpressions;
using Backend.Data;
using Backend.Models;
using Backend.Scraper;
using Backend.Core.Logic;
using Backend.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace Backend.Services;

public class LinkedInScraperService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<LinkedInScraperService> _logger;
    private readonly ScraperTriggerService _triggerService;
    private readonly BrowserOrchestrator _browserOrchestrator;
    private readonly ExpoPushService _pushService;

    public LinkedInScraperService(
        IServiceProvider serviceProvider,
        ILogger<LinkedInScraperService> logger,
        ScraperTriggerService triggerService,
        BrowserOrchestrator browserOrchestrator,
        ExpoPushService pushService)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _triggerService = triggerService;
        _browserOrchestrator = browserOrchestrator;
        _pushService = pushService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation("══════════════════════════════════════════════════");
                _logger.LogInformation("🚀 Raspagem iniciada às {Time}", DateTime.Now.ToString("HH:mm:ss"));

                _triggerService.SetScraping(true);
                await ScrapeJobsAsync();
                _triggerService.SetScraping(false);

                int intervalMinutes = 30;
                using (var scope = _serviceProvider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var s = await db.SearchSettings.FirstOrDefaultAsync(stoppingToken);
                    if (s != null && s.ScrapeIntervalMinutes > 0)
                        intervalMinutes = s.ScrapeIntervalMinutes;
                }

                _logger.LogInformation("⏳ Próxima raspagem em {Min}min (às {Time})",
                    intervalMinutes, DateTime.Now.AddMinutes(intervalMinutes).ToString("HH:mm:ss"));
                _logger.LogInformation("══════════════════════════════════════════════════\n");

                using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                var delayTask = Task.Delay(TimeSpan.FromMinutes(intervalMinutes), waitCts.Token);
                var triggerTask = _triggerService.Reader.WaitToReadAsync(waitCts.Token).AsTask();

                await Task.WhenAny(delayTask, triggerTask);
                await waitCts.CancelAsync();

                while (_triggerService.Reader.TryRead(out _)) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _triggerService.SetScraping(false);
                _logger.LogError(ex, "❌ Erro fatal no loop do Scraper: {ExType}", ex.GetType().Name);
                try { await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
        await _browserOrchestrator.DisposeAsync();
    }

    private List<string> ExtrairPalavrasChave(string keywordQuery)
    {
        var terms = new List<string>();
        var matches = Regex.Matches(keywordQuery, "\"([^\"]+)\"");
        foreach (Match match in matches)
        {
            if (match.Groups.Count > 1)
                terms.Add(match.Groups[1].Value.ToLowerInvariant());
        }
        return terms;
    }

    private async Task ScrapeJobsAsync()
    {
        var sw = Stopwatch.StartNew();
        var result = new ScrapeResult { RunAt = DateTime.UtcNow };
        int deletedCount = 0;

        IBrowserContext? context = null;
        IPage? listPage = null;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            deletedCount = await db.Jobs
                .Where(j => j.DateScraped < DateTime.UtcNow.AddDays(-1))
                .ExecuteDeleteAsync();
            result.JobsDeleted = deletedCount;
            
            if (deletedCount > 0)
                _logger.LogInformation("🧹 {Count} vagas antigas removidas.", deletedCount);

            var settings = await db.SearchSettings.FirstOrDefaultAsync() ?? new SearchSettings();
            string keyword = Uri.EscapeDataString(settings.Keywords);
            string location = Uri.EscapeDataString(settings.Location);
            string wType = settings.WorkplaceType.ToString();
            string token = settings.ExpoPushToken;

            bool isStrictSearch = settings.Keywords.StartsWith("title:(");
            List<string> requiredTerms = ExtrairPalavrasChave(settings.Keywords);

            _logger.LogInformation("🔑 Keywords: {KW} | Location: {Loc} | Strict Mode: {Strict}",
                settings.Keywords, settings.Location, isStrictSearch);

            string searchUrl = $"https://www.linkedin.com/jobs/search?keywords={keyword}&location={location}&f_TPR=r86400&f_WT={wType}";

            context = await _browserOrchestrator.CreateContextAsync();
            listPage = await context.NewPageAsync();

            await listPage.RouteAsync("**/*.{png,jpg,jpeg,gif,webp,svg,ico,woff,woff2,ttf}", async route => await route.AbortAsync());

            _logger.LogInformation("🌐 Abrindo LinkedIn Jobs...");
            try
            {
                await listPage.GotoAsync(searchUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 30_000 });
            }
            catch (TimeoutException)
            {
                result.Status = "timeout";
                result.ErrorMessage = "Timeout ao navegar para listagem.";
                _logger.LogError("⏱️ Timeout ao carregar a página de listagem.");
                return;
            }

            await Task.Delay(2000);
            var pageTitle = await listPage.TitleAsync();
            var pageTitleLow = pageTitle.ToLowerInvariant();
            result.PageTitle = pageTitle;

            if (pageTitleLow.Contains("login") || pageTitleLow.Contains("sign in") || pageTitleLow.Contains("join linkedin"))
            {
                result.Status = "auth_wall";
                result.ErrorMessage = $"Auth Wall detectado.";
                return;
            }
            if (pageTitleLow.Contains("captcha") || pageTitleLow.Contains("security check") || pageTitleLow.Contains("robot") || pageTitleLow.Contains("challenge"))
            {
                result.Status = "captcha";
                result.ErrorMessage = $"CAPTCHA detectado.";
                return;
            }

            var jobCards = await listPage.QuerySelectorAllAsync("a.base-card__full-link");
            result.JobsFound = jobCards.Count;
            _logger.LogInformation("🔍 {Count} cards encontrados.", jobCards.Count);

            if (jobCards.Count == 0)
            {
                result.Status = "empty";
                result.ErrorMessage = $"Nenhum card. Titulo: '{pageTitle}'";
                return;
            }

            var links = new List<(string link, long linkedId)>();
            foreach (var card in jobCards)
            {
                string href = await card.GetAttributeAsync("href") ?? "";
                href = href.Split('?')[0];
                var idMatch = Regex.Match(href, @"\d{8,10}");
                long linkedId = idMatch.Success ? long.Parse(idMatch.Value) : 0;
                if (linkedId != 0) links.Add((href, linkedId));
            }
            
            await listPage.CloseAsync();
            listPage = null;

            int novas = 0;
            int filtradas = 0;
            int skip = 0;
            var novasVagas = new List<JobListing>();

            foreach (var (link, linkedId) in links)
            {
                if (db.Jobs.Any(j => j.LinkedInId == linkedId || j.Link == link))
                {
                    skip++;
                    continue;
                }

                IPage? detailPage = null;
                try
                {
                    detailPage = await context.NewPageAsync();
                    await detailPage.RouteAsync("**/*.{png,jpg,jpeg,gif,webp,svg,ico,woff,woff2,ttf}", async route => await route.AbortAsync());

                    await detailPage.GotoAsync(link, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 20_000 });
                    await detailPage.WaitForSelectorAsync(".top-card-layout__title", new PageWaitForSelectorOptions { Timeout = 8000 });

                    var parsed = await LinkedInDomParser.ParseJobPageAsync(detailPage);
                    var eval = JobEvaluationRule.EvaluateJob(parsed.TopText, parsed.Description, parsed.CompanyName, parsed.JsonLd, parsed.Title);

                    if (eval.IsTrash || parsed.ApplicantsCount.Contains("Over 200 applicants", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogInformation("🚫  Filtrada (Lixo/Empresa/Concorrência Alta): \"{Title}\"", parsed.Title);
                        filtradas++;
                        continue;
                    }

                    if (isStrictSearch && requiredTerms.Count > 0)
                    {
                        string tLow = parsed.Title.ToLowerInvariant();
                        bool temKeyword = false;
                        foreach (var term in requiredTerms)
                        {
                            if (tLow.Contains(term) || (term == "c#" && tLow.Contains("c sharp")))
                            {
                                temKeyword = true;
                                break;
                            }
                        }
                        if (!temKeyword)
                        {
                            _logger.LogWarning("🛡️  Filtrada (Strict Mode): \"{Title}\"", parsed.Title);
                            filtradas++;
                            continue;
                        }
                    }

                    bool workplaceValido = false;
                    if (wType == "2") workplaceValido = (eval.WorkplaceType == "Remoto" || eval.WorkplaceType == "Indefinido");
                    else if (wType == "3") workplaceValido = (eval.WorkplaceType == "Híbrido" || eval.WorkplaceType == "Remoto" || eval.WorkplaceType == "Indefinido");
                    else workplaceValido = true;

                    if (!workplaceValido)
                    {
                        _logger.LogInformation("🗑️  Filtrada (Modelo): \"{Title}\" = {Real}", parsed.Title, eval.WorkplaceType);
                        filtradas++;
                        continue;
                    }

                    var novaVaga = new JobListing
                    {
                        LinkedInId = linkedId,
                        Title = parsed.Title != "" ? parsed.Title : "Sem Título",
                        Company = parsed.CompanyName,
                        Location = parsed.Location,
                        WorkplaceType = eval.WorkplaceType,
                        EmploymentType = parsed.EmpType,
                        IsEasyApply = parsed.EasyApply,
                        IsEnglish = eval.IsEnglish,
                        IsUndefined = eval.IsUndefined,
                        TimePosted = parsed.TimePosted,
                        ApplicantCount = parsed.ApplicantsCount,
                        Description = parsed.Description,
                        Link = link
                    };

                    novasVagas.Add(novaVaga);
                    novas++;
                    _logger.LogInformation("✅ Nova: \"{Title}\" @ {Company}", novaVaga.Title, novaVaga.Company);

                    await Task.Delay(500);
                }
                catch (Exception)
                {
                    skip++;
                    continue;
                }
                finally
                {
                    if (detailPage != null) { try { await detailPage.CloseAsync(); } catch { } }
                }
            }

            if (novasVagas.Count > 0)
            {
                db.Jobs.AddRange(novasVagas);
                await db.SaveChangesAsync();

                foreach (var vaga in novasVagas)
                {
                    if (!vaga.IsEnglish && !vaga.IsUndefined)
                    {
                        string cleanDesc = Regex.Replace(vaga.Description ?? "", @"\s+", " ").Trim();
                        string shortDesc = cleanDesc.Length > 90 ? cleanDesc.Substring(0, 90) + "..." : cleanDesc;
                        string body = $"{vaga.Company} · {vaga.WorkplaceType} | {vaga.ApplicantCount}\n{shortDesc}";
                        
                        await _pushService.SendPushNotificationAsync(token, "New Job: " + vaga.Title, body, new { urlVaga = vaga.Link });
                        await Task.Delay(1500);
                    }
                }
            }

            result.Status = "ok";
            result.Success = true;
            result.JobsNew = novas;
            result.JobsFiltered = filtradas;
            result.JobsSkipped = skip;
            _logger.LogInformation("📊 Resultado → {New} novas | {Filtered} filtradas | {Skip} skip", novas, filtradas, skip);
        }
        catch (Exception ex)
        {
            result.Status = "error";
            result.Success = false;
            result.ErrorMessage = $"{ex.GetType().Name}: {ex.Message}";
            throw;
        }
        finally
        {
            if (listPage != null) { try { await listPage.CloseAsync(); } catch { } }
            if (context != null) { try { await context.DisposeAsync(); } catch { } }
            sw.Stop();
            result.DurationSeconds = sw.Elapsed.TotalSeconds;
            _triggerService.SetLastResult(result);
            _logger.LogInformation("⏱️ Duração: {Sec:F1}s", sw.Elapsed.TotalSeconds);
        }
    }
}
