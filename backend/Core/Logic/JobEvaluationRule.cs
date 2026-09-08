namespace Backend.Core.Logic;

public static class JobEvaluationRule
{
    public static (bool IsEnglish, bool IsTrash, bool IsUndefined, string WorkplaceType) EvaluateJob(
        string topText, string desc, string companyName, string jsonLd, string title)
    {
        string topTextLow = topText.ToLowerInvariant();
        string descLow = desc.ToLowerInvariant();
        string titleLow = title.ToLowerInvariant();
        string companyNameLow = companyName.ToLowerInvariant();

        bool isTrash = false;
        if (companyNameLow.Contains("bairesdev"))
        {
            isTrash = true;
        }

        bool ruim = titleLow.Contains("suporte") ||
                    titleLow.Contains("help desk") ||
                    titleLow.Contains("vendas") ||
                    titleLow.Contains("atendimento") ||
                    titleLow.Contains("professor") ||
                    titleLow.Contains("tutor") ||
                    titleLow.Contains("analista de suporte");
                    
        if (ruim)
        {
            isTrash = true;
        }

        bool isEnglish = false;
        var englishWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "the", "and", "of", "to", "in", "for", "with", "on", "as", "is", "at", "by",
            "this", "are", "be", "that", "or", "from", "your", "you", "we", "will", "our",
            "can", "has", "have", "which", "what", "all", "an", "if", "their", "about",
            "more", "when", "there", "who", "would", "how", "team", "experience", "work",
            "skills", "knowledge", "ability", "development", "software", "years", "business"
        };
        var descWords = desc.Split(new[] { ' ', '.', ',', '\n', '\r', ':', ';', '(', ')', '[', ']', '-', '/', '!', '?' }, StringSplitOptions.RemoveEmptyEntries);
        int engCount = 0;
        foreach (var w in descWords) {
            if (englishWords.Contains(w)) engCount++;
        }
        if (descWords.Length > 0 && ((double)engCount / descWords.Length) > 0.15) {
            isEnglish = true;
        } else if (engCount > 15) {
            isEnglish = true;
        }

        string wpLabelReal = "";
        bool isTelecommute = jsonLd.Contains("\"jobLocationType\":\"TELECOMMUTE\"") || jsonLd.Contains("\"jobLocationType\": \"TELECOMMUTE\"");

        if (topTextLow.Contains("híbrido") || topTextLow.Contains("hybrid") || topTextLow.Contains("hibrido") || topTextLow.Contains("ibrido") ||
            descLow.Contains("híbrido") || descLow.Contains("hybrid") || descLow.Contains("hibrido") || descLow.Contains("ibrido") ||
            titleLow.Contains("híbrido") || titleLow.Contains("hybrid") || titleLow.Contains("hibrido") || titleLow.Contains("ibrido"))
        {
            wpLabelReal = "Híbrido";
        }
        else if (isTelecommute || topTextLow.Contains("remoto") || topTextLow.Contains("remote") || topTextLow.Contains("smart working") || topTextLow.Contains("home office") ||
                 descLow.Contains("remoto") || descLow.Contains("remote") || descLow.Contains("smart working") || descLow.Contains("remote working") || descLow.Contains("home office") || descLow.Contains("teletrabalho") ||
                 titleLow.Contains("remoto") || titleLow.Contains("remote") || titleLow.Contains("home office"))
        {
            wpLabelReal = "Remoto";
        }
        else if (topTextLow.Contains("presencial") || topTextLow.Contains("on-site") || topTextLow.Contains("onsite") || topTextLow.Contains("in sede") ||
                 descLow.Contains("presencial") || descLow.Contains("on-site") || descLow.Contains("onsite") || descLow.Contains("in sede") || descLow.Contains("in presenza") ||
                 titleLow.Contains("presencial") || titleLow.Contains("on-site") || titleLow.Contains("onsite"))
        {
            wpLabelReal = "Presencial";
        }
        else
        {
            wpLabelReal = "Indefinido";
        }

        bool isUndefined = (wpLabelReal == "Indefinido");

        return (isEnglish, isTrash, isUndefined, wpLabelReal);
    }
}
