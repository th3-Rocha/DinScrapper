import QtQuick
import QtQuick.Controls
import Quickshell
import Quickshell.Io
import qs.Commons
import qs.Ui

// Jobnator panel for the Omarchy bar. Talks to the server's /api/v1 with the API token.
// Views: jobs (list + detail), filters (rules), searches (profiles), activity, settings.
Panel {
  id: root
  moduleName: "rocha.jobnator"
  ipcTarget: "rocha.jobnator"
  manageIpc: false

  property var anchorItem: null
  property var hostWidget: null
  readonly property var barIdentity: hostWidget || root
  readonly property color contentForeground: bar ? bar.foreground : Color.foreground
  readonly property string contentFontFamily: bar ? bar.fontFamily : Style.font.family
  readonly property color dimForeground: Qt.darker(contentForeground, 1.3)
  readonly property color okColor: "#4ade80"
  readonly property color warnColor: "#fbbf24"
  readonly property color badColor: Color.urgent || "#f87171"

  // Texts used by the bar button tooltip.
  function tr(key) { return key === "notConnected" ? "not connected" : key === "newJobs" ? "new jobs" : key }

  // ---- Reusable bits ------------------------------------------------------
  // Inline components can't see ids of this file, so they take what they need as properties.

  component Chips: Flow {
    id: chips
    property var options: []     // [{ value, label }]
    property var values: []      // selected values
    signal picked(string value)
    spacing: Style.space(6)
    Repeater {
      model: chips.options
      Button {
        text: modelData.label
        selected: chips.values.indexOf(modelData.value) !== -1
        onClicked: chips.picked(modelData.value)
      }
    }
  }

  component Field: Column {
    id: field
    property string label: ""
    property string value: ""
    property string placeholder: ""
    property color labelColor: Color.foreground
    property bool secret: false
    signal edited(string text)
    signal accepted()
    spacing: Style.space(3)
    // Typing breaks the `text` binding, so changes made from code are pushed in explicitly.
    onValueChanged: if (input.text !== value) input.text = value
    Text {
      visible: field.label !== ""
      text: field.label
      color: field.labelColor
      font.pixelSize: Style.font.bodySmall
    }
    TextField {
      id: input
      width: field.width
      text: field.value
      password: field.secret
      placeholderText: field.placeholder
      onTextEdited: field.edited(text)
      onAccepted: field.accepted()
    }
  }

  component Note: Text {
    wrapMode: Text.WordWrap
    font.pixelSize: Style.font.bodySmall
  }

  // ---- Options ------------------------------------------------------------
  readonly property var languageOptions: [{ value: "pt", label: "🇧🇷 PT" }, { value: "en", label: "🇬🇧 EN" }, { value: "it", label: "🇮🇹 IT" }]
  readonly property var workplaceOptions: [{ value: "remote", label: "Remote" }, { value: "hybrid", label: "Hybrid" }, { value: "onSite", label: "On-site" }]
  readonly property var sourceOptions: [
    { value: "linkedIn", label: "LinkedIn" }, { value: "gupy", label: "Gupy" }, { value: "talent", label: "Talent.com" },
    { value: "himalayas", label: "Himalayas" }, { value: "jobrapido", label: "Jobrapido" }]
  readonly property var sortOptions: [{ value: "scraped", label: "Newest" }, { value: "posted", label: "Posted" }, { value: "applicants", label: "Fewest applicants" }, { value: "score", label: "Best match" }]
  readonly property var statusTabs: [
    { value: "new", label: "New" }, { value: "seen", label: "Seen" }, { value: "saved", label: "Saved" },
    { value: "applied", label: "Applied" }, { value: "dismissed", label: "Dismissed" }, { value: "hidden", label: "Hidden" }]
  readonly property var targetOptions: [{ value: "company", label: "Company" }, { value: "title", label: "Title" }, { value: "description", label: "Description" }, { value: "location", label: "Location" }]
  readonly property var matchOptions: [{ value: "contains", label: "Contains" }, { value: "wholeWord", label: "Whole word" }, { value: "exact", label: "Exact" }, { value: "regex", label: "Regex" }]
  readonly property var actionOptions: [{ value: "drop", label: "Drop" }, { value: "hide", label: "Hide" }, { value: "allow", label: "Always allow" }]
  readonly property var modeOptions: [{ value: "perJob", label: "One per job" }, { value: "digest", label: "Summary per search" }]

  function labelOf(options, value) {
    for (var i = 0; i < options.length; i++) if (options[i].value === value) return options[i].label
    return value
  }
  function toggled(list, value) {
    var out = (list || []).slice()
    var i = out.indexOf(value)
    if (i === -1) out.push(value); else out.splice(i, 1)
    return out
  }
  function csv(list) { return (list || []).join(", ") }
  function fromCsv(text) { return (text || "").split(",").map(function(s) { return s.trim() }).filter(function(s) { return s !== "" }) }
  function intOrNull(text) { var n = parseInt(text); return isNaN(n) ? null : Math.max(0, n) }
  function ago(iso) {
    if (!iso) return ""
    var m = Math.max(0, Math.floor((Date.now() - new Date(iso).getTime()) / 60000))
    if (m < 1) return "just now"
    if (m < 60) return m + " min ago"
    var h = Math.floor(m / 60)
    return h < 24 ? h + " h ago" : Math.floor(h / 24) + " d ago"
  }
  function until(iso) {
    if (!iso) return ""
    var m = Math.max(1, Math.round((new Date(iso).getTime() - Date.now()) / 60000))
    return m < 60 ? "in " + m + " min" : "in " + Math.round(m / 60) + " h"
  }
  function flag(language) { return language === "pt" ? "🇧🇷" : language === "it" ? "🇮🇹" : language === "en" ? "🇬🇧" : "🌐" }
  function applicantsText(n) { return n === null || n === undefined || n < 0 ? "" : (n > 200 ? "200+" : n) + " applicants" }
  function escapeHtml(s) { return String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;") }
  // Description as styled text with the user's skills highlighted.
  function highlighted(text) {
    var html = escapeHtml(text || "")
    var words = (serverSettings && serverSettings.highlightKeywords) || []
    var terms = words.map(function(w) { return w.trim() }).filter(function(w) { return w !== "" })
      .map(function(w) { return escapeHtml(w).replace(/[.*+?^${}()|[\]\\]/g, "\\$&") })
    if (terms.length > 0) html = html.replace(new RegExp("(" + terms.join("|") + ")", "gi"), "<b><font color=\"" + warnColor + "\">$1</font></b>")
    return html.replace(/\n/g, "<br>")
  }

  // ---- State --------------------------------------------------------------
  readonly property string settingsPath: Quickshell.env("HOME") + "/.config/jobnator/settings.json"
  property string apiUrl: ""
  property string apiToken: ""
  readonly property bool hasUrl: apiUrl !== "" && apiToken !== ""
  property bool setupMode: false
  property string urlDraft: ""
  property string tokenDraft: ""
  property string statusError: ""
  property string flash: ""          // short feedback line ("Saved", errors…)
  property bool isTesting: false
  property bool isScraping: false
  property bool loadingJobs: false
  property bool autoOpen: false
  property string confirmDelete: ""   // "" | "some" | "all": which delete button is waiting for a second click

  property string activeTab: "jobs"   // jobs | detail | filters | searches | activity | settings

  // Jobs list
  property string statusTab: "new"
  property string languageFilter: ""
  property string workplaceFilter: ""
  property string sourceFilter: ""
  property string sortBy: "scraped"
  property string searchText: ""
  property bool showFilters: false
  property var counts: ({})
  property var newJobs: []            // status=new, drives the bar counter and auto-open
  property var seenJobMap: ({})
  readonly property int jobCount: counts["new"] || 0

  // Detail
  property var detail: null           // { job, description }
  property string noteDraft: ""
  property string blockWordDraft: ""

  // Server data
  property var serverSettings: null
  property var settingsDraft: null
  property string skillsDraft: ""
  property var profiles: []
  property var profileDraft: null     // profile being edited (id 0 = new)
  property string titleTermsDraft: ""
  property var rules: []
  property var ruleDraft: ({ target: "company", matchType: "contains", value: "", action: "hide", profileId: null, enabled: true })
  property string ruleTestResult: ""
  property var scraperStatus: null
  property var stats: null
  property var runs: []
  readonly property bool scraperPaused: serverSettings ? serverSettings.scraperPaused === true : false

  ListModel { id: jobsModel }

  onActiveTabChanged: loadTab()
  onStatusTabChanged: fetchList()
  onLanguageFilterChanged: fetchList()
  onWorkplaceFilterChanged: fetchList()
  onSourceFilterChanged: fetchList()
  onSortByChanged: fetchList()

  function loadTab() {
    if (!hasUrl) return
    flash = ""
    if (activeTab === "jobs") fetchList()
    else if (activeTab === "filters") { fetchRules(); fetchProfiles() }
    else if (activeTab === "searches") fetchProfiles()
    else if (activeTab === "activity") fetchActivity()
    else if (activeTab === "settings") { fetchServerSettings(); fetchProfiles() }
  }

  function open() { root.controller.show(); root.refresh() }
  function close() { root.controller.hide() }
  function toggle() { if (root.opened) root.close(); else root.open() }
  function switchPanel(direction) {
    if (root.bar && typeof root.bar.switchPanelFrom === "function") return root.bar.switchPanelFrom(root.barIdentity, direction)
    return false
  }
  function say(text) { flash = text; flashTimer.restart() }

  // ---- Persistence (~/.config/jobnator/settings.json) -----------------------
  function loadSettingsFromText(text) {
    var parsed = {}
    try { parsed = JSON.parse(text || "{}") } catch (e) { parsed = {} }
    root.autoOpen = parsed.autoOpen === true || parsed.pluginAutoOpenChrome === true
    if (typeof parsed.languageFilter === "string") root.languageFilter = parsed.languageFilter
    if (typeof parsed.workplaceFilter === "string") root.workplaceFilter = parsed.workplaceFilter
    if (typeof parsed.sourceFilter === "string") root.sourceFilter = parsed.sourceFilter
    if (typeof parsed.sortBy === "string") root.sortBy = parsed.sortBy
    root.apiUrl = typeof parsed.apiUrl === "string" ? parsed.apiUrl.trim().replace(/\/$/, "") : ""
    root.apiToken = typeof parsed.apiToken === "string" ? parsed.apiToken.trim() : ""
    root.urlDraft = root.apiUrl
    root.tokenDraft = root.apiToken
    root.setupMode = !root.hasUrl
    if (root.hasUrl) { refresh(); fetchServerSettings() }
  }

  function persistSettings() {
    settingsFile.setText(JSON.stringify({
      apiUrl: root.apiUrl, apiToken: root.apiToken, autoOpen: root.autoOpen,
      languageFilter: root.languageFilter, workplaceFilter: root.workplaceFilter,
      sourceFilter: root.sourceFilter, sortBy: root.sortBy
    }, null, 2) + "\n")
  }

  // ---- HTTP via curl (argument arrays: no shell, nothing is interpolated) ----
  function curlArgs(method, path, body) {
    var args = ["curl", "-s", "-f", "--max-time", "20", "-X", method,
                "-H", "Authorization: Bearer " + root.apiToken, "-H", "Accept: application/json"]
    if (body !== undefined) args = args.concat(["-H", "Content-Type: application/json", "-d", JSON.stringify(body)])
    return args.concat([root.apiUrl + path])
  }

  function run(method, path, body, onDone) {
    var proc = processComponent.createObject(root, { command: curlArgs(method, path, body) })
    proc.done.connect(function(code, text) {
      if (onDone) onDone(code, text)
      proc.destroy()
    })
    proc.running = true
  }

  // GET that parses JSON and only calls back on success.
  function getJson(path, onData) {
    run("GET", path, undefined, function(code, text) {
      if (code !== 0) return
      try { onData(JSON.parse(text)) } catch (e) {}
    })
  }

  function parsePairing(text) {
    var m = /^jobnator:\/\/pair\?(.+)$/i.exec((text || "").trim())
    if (!m) return null
    var out = {}
    m[1].split("&").forEach(function(p) { var kv = p.split("="); out[decodeURIComponent(kv[0])] = decodeURIComponent(kv[1] || "") })
    return out.url && out.token ? out : null
  }

  function testAndConnect() {
    var pair = parsePairing(root.urlDraft)
    var url = (pair ? pair.url : root.urlDraft).trim().replace(/\/$/, "")
    var token = (pair ? pair.token : root.tokenDraft).trim()
    if (!url || !token) { root.statusError = "Enter the server URL and the API token."; return }
    if (!/^https?:\/\//.test(url)) url = "https://" + url
    root.isTesting = true
    root.statusError = ""
    var saved = { url: root.apiUrl, token: root.apiToken }
    root.apiUrl = url
    root.apiToken = token
    run("GET", "/api/v1/ping", undefined, function(code, text) {
      root.isTesting = false
      var ok = false
      try { ok = code === 0 && JSON.parse(text).ok === true } catch (e) {}
      if (ok) {
        root.setupMode = false
        root.seenJobMap = ({})
        persistSettings()
        refresh()
        fetchServerSettings()
      } else {
        root.apiUrl = saved.url
        root.apiToken = saved.token
        root.statusError = "Could not connect: check the URL and token."
      }
    })
  }

  // ---- Jobs -----------------------------------------------------------------
  function refresh() {
    if (!root.hasUrl) return
    getJson("/api/v1/jobs/counts", function(d) { root.counts = d })
    getJson("/api/v1/jobs?status=new&limit=100", function(d) {
      handleAutoOpen(d.items || [])
      root.newJobs = d.items || []
    })
    if (root.opened) loadTab()
  }

  function listPath() {
    var q = "/api/v1/jobs?limit=100&status=" + statusTab + "&sort=" + sortBy
    if (languageFilter !== "") q += "&language=" + languageFilter
    if (workplaceFilter !== "") q += "&workplace=" + workplaceFilter
    if (sourceFilter !== "") q += "&source=" + sourceFilter
    if (searchText.trim() !== "") q += "&q=" + encodeURIComponent(searchText.trim())
    return q
  }

  function fetchList() {
    if (!root.hasUrl) return
    root.loadingJobs = true
    run("GET", listPath(), undefined, function(code, text) {
      root.loadingJobs = false
      if (code !== 0) return
      try {
        var items = JSON.parse(text).items || []
        jobsModel.clear()
        for (var i = 0; i < items.length; i++) {
          var j = items[i]
          jobsModel.append({
            jobId: j.id, title: j.title || "", company: j.company || "", location: j.location || "",
            url: j.url || "", status: j.status, workplace: j.workplaceType, language: j.language,
            source: j.source, easyApply: Boolean(j.isEasyApply),
            applicants: j.applicantCount === null ? -1 : j.applicantCount, score: j.matchScore || 0,
            when: ago(j.postedAt || j.scrapedAt), snippet: j.snippet || ""
          })
        }
      } catch (e) {}
    })
  }

  // Same rules as the server's push filters (NotificationService.ShouldNotify).
  function shouldNotify(j) {
    var s = root.serverSettings
    if (!s || j.status !== "new") return false
    function allowed(list, v) { return !list || list.length === 0 || list.indexOf(v) !== -1 }
    return allowed(s.notifyLanguages, j.language) && allowed(s.notifyWorkplaceTypes, j.workplaceType) &&
           allowed(s.notifySources, j.source) && (j.matchScore || 0) >= (s.notifyMinMatchScore || 0) &&
           (s.notifyMaxApplicants === null || j.applicantCount === null || j.applicantCount <= s.notifyMaxApplicants) &&
           (!s.notifyEasyApplyOnly || j.isEasyApply)
  }

  function handleAutoOpen(items) {
    var map = root.seenJobMap
    var initial = Object.keys(map).length === 0
    for (var i = 0; i < items.length; i++) {
      var key = String(items[i].id)
      if (map[key]) continue
      map[key] = true
      if (!initial && root.autoOpen && shouldNotify(items[i])) openJob(items[i].url, items[i].id, true)
    }
    root.seenJobMap = map
  }

  // The mkdir lock keeps multi-monitor bar instances from opening the same job twice.
  function openJob(url, jobId, isAuto) {
    if (!url) return
    var lock = "/tmp/jobnator_open_" + jobId
    var cmd = isAuto
      ? ["sh", "-c", "mkdir \"$1\" 2>/dev/null && exec xdg-open \"$2\"", "jobnator", lock, url]
      : ["xdg-open", url]
    var proc = processComponent.createObject(root, { command: cmd })
    proc.done.connect(function() { proc.destroy() })
    proc.running = true
  }

  function afterJobChange() {
    getJson("/api/v1/jobs/counts", function(d) { root.counts = d })
    fetchList()
  }

  function setStatus(jobId, status) {
    run("PATCH", "/api/v1/jobs/" + jobId, { status: status }, function(code) {
      if (code !== 0) { say("Could not update the job."); return }
      if (root.detail && root.detail.job.id === jobId) openDetail(jobId)
      afterJobChange()
    })
  }

  function openAndMarkSeen(url, jobId, status) {
    openJob(url, jobId, false)
    if (status === "new") setStatus(jobId, "seen")
  }

  function openDetail(jobId) {
    getJson("/api/v1/jobs/" + jobId, function(d) {
      root.detail = d
      root.noteDraft = d.job.note || ""
      root.blockWordDraft = ""
      root.activeTab = "detail"
      if (d.job.status === "new") run("PATCH", "/api/v1/jobs/" + jobId, { status: "seen" }, function() { afterJobChange() })
    })
  }

  function saveNote() {
    if (!root.detail) return
    run("PATCH", "/api/v1/jobs/" + root.detail.job.id, { note: root.noteDraft }, function(code) { say(code === 0 ? "Note saved." : "Could not save the note.") })
  }

  function blockFromDetail(target, value) {
    if (!root.detail) return
    var body = { target: target, action: "hide" }
    if (value) body.value = value
    run("POST", "/api/v1/jobs/" + root.detail.job.id + "/block", body, function(code, text) {
      if (code !== 0) { say("Could not create the filter."); return }
      var hidden = 0
      try { hidden = JSON.parse(text).hiddenCount } catch (e) {}
      say("Filter created. " + hidden + " job(s) hidden.")
      root.activeTab = "jobs"
      afterJobChange()
    })
  }

  function triggerScrape(profileId) {
    if (!root.hasUrl || root.isScraping) return
    root.isScraping = true
    run("POST", "/api/v1/scrape-runs", { profileId: profileId === undefined ? null : profileId }, function(code) {
      root.isScraping = false
      say(code === 0 ? "Search started. New jobs appear in a few minutes." : "Could not start the search.")
      scrapeRefreshTimer.restart()
    })
  }

  // everything = true also deletes saved and applied jobs.
  function clearJobs(everything) {
    run("DELETE", "/api/v1/jobs" + (everything ? "?all=true" : ""), undefined, function(code, text) {
      var n = 0
      try { n = JSON.parse(text).deleted } catch (e) {}
      say(code !== 0 ? "Could not delete the jobs." : n + " job(s) deleted" + (everything ? "." : " (saved and applied are kept)."))
      root.confirmDelete = ""
      root.seenJobMap = ({})
      refresh()
    })
  }

  // ---- Settings ---------------------------------------------------------------
  function fetchServerSettings() {
    getJson("/api/v1/settings", function(d) {
      root.serverSettings = d
      root.settingsDraft = JSON.parse(JSON.stringify(d))
      root.skillsDraft = csv(d.highlightKeywords)
    })
  }

  function setDraft(key, value) {
    var d = JSON.parse(JSON.stringify(root.settingsDraft))
    d[key] = value
    root.settingsDraft = d
  }

  function putSettings(body, message) {
    run("PUT", "/api/v1/settings", body, function(code, text) {
      if (code !== 0) { say("Could not save: check the values (times as HH:mm, a valid time zone)."); return }
      try {
        root.serverSettings = JSON.parse(text)
        root.settingsDraft = JSON.parse(text)
        root.skillsDraft = csv(root.serverSettings.highlightKeywords)
      } catch (e) {}
      say(message)
    })
  }

  function saveSettings() {
    if (!root.settingsDraft) return
    var body = JSON.parse(JSON.stringify(root.settingsDraft))
    body.highlightKeywords = fromCsv(root.skillsDraft)
    putSettings(body, "Settings saved.")
  }

  // Pausing applies right away, without touching unsaved edits in the form.
  function setPaused(paused) {
    if (!root.serverSettings) return
    var body = JSON.parse(JSON.stringify(root.serverSettings))
    body.scraperPaused = paused
    putSettings(body, paused ? "Searches paused." : "Searches resumed.")
  }

  // ---- Searches (profiles) ------------------------------------------------------
  function fetchProfiles() { getJson("/api/v1/profiles", function(d) { root.profiles = d }) }

  function profileBody(profile) {
    var body = JSON.parse(JSON.stringify(profile))
    delete body.id
    delete body.createdAt
    return body
  }

  function updateProfile(profile, changes) {
    var body = profileBody(profile)
    for (var k in changes) body[k] = changes[k]
    run("PUT", "/api/v1/profiles/" + profile.id, body, function(code) {
      if (code !== 0) say("Could not save the search.")
      fetchProfiles()
    })
  }

  function newProfile() {
    root.profileDraft = {
      id: 0, name: "", keywords: "", location: "Brazil", workplaceTypes: ["remote"], sources: ["linkedIn"],
      titleMustContain: [], acceptedLanguages: [], maxApplicants: 200, maxPages: 2, intervalMinutes: 30, enabled: true
    }
    root.titleTermsDraft = ""
  }

  function editProfile(profile) {
    root.profileDraft = JSON.parse(JSON.stringify(profile))
    root.titleTermsDraft = csv(profile.titleMustContain)
  }

  function setProfileDraft(key, value) {
    var d = JSON.parse(JSON.stringify(root.profileDraft))
    d[key] = value
    root.profileDraft = d
  }

  function saveProfile() {
    var d = root.profileDraft
    if (!d || d.name.trim() === "" || d.keywords.trim() === "") { say("Name and keywords are required."); return }
    var body = profileBody(d)
    body.titleMustContain = fromCsv(root.titleTermsDraft)
    var isNew = d.id === 0
    run(isNew ? "POST" : "PUT", "/api/v1/profiles" + (isNew ? "" : "/" + d.id), body, function(code) {
      if (code !== 0) { say("Could not save: interval 10–1440 min, pages 1–10."); return }
      root.profileDraft = null
      say("Search saved.")
      fetchProfiles()
    })
  }

  function deleteProfile(id) {
    run("DELETE", "/api/v1/profiles/" + id, undefined, function(code) {
      root.profileDraft = null
      say(code === 0 ? "Search deleted." : "Could not delete the search.")
      fetchProfiles()
    })
  }

  // ---- Filters (rules) ------------------------------------------------------------
  function fetchRules() { getJson("/api/v1/rules", function(d) { root.rules = d }) }

  function setRuleDraft(key, value) {
    var d = JSON.parse(JSON.stringify(root.ruleDraft))
    d[key] = value
    root.ruleDraft = d
    root.ruleTestResult = ""
  }

  function testRule() {
    var d = root.ruleDraft
    run("POST", "/api/v1/rules/test", { target: d.target, matchType: d.matchType, value: d.value }, function(code, text) {
      if (code !== 0) { root.ruleTestResult = "Invalid filter (check the regex)."; return }
      try {
        var r = JSON.parse(text)
        root.ruleTestResult = "Matches " + r.matches + " of " + r.checked + " recent jobs" + (r.examples.length ? ": " + r.examples.slice(0, 3).join(" · ") : "")
      } catch (e) {}
    })
  }

  function addRule() {
    if (root.ruleDraft.value.trim() === "") { say("Type the text of the filter."); return }
    run("POST", "/api/v1/rules", root.ruleDraft, function(code) {
      if (code !== 0) { say("Could not create the filter."); return }
      setRuleDraft("value", "")
      say("Filter created.")
      fetchRules()
      afterJobChange()
    })
  }

  function toggleRule(rule) {
    var body = { target: rule.target, matchType: rule.matchType, value: rule.value, action: rule.action, profileId: rule.profileId, enabled: !rule.enabled }
    run("PUT", "/api/v1/rules/" + rule.id, body, function() { fetchRules() })
  }

  function deleteRule(id) { run("DELETE", "/api/v1/rules/" + id, undefined, function() { fetchRules() }) }

  function profileName(id) {
    for (var i = 0; i < profiles.length; i++) if (profiles[i].id === id) return profiles[i].name
    return ""
  }

  // ---- Activity -----------------------------------------------------------------------
  function fetchActivity() {
    getJson("/api/v1/scrape-runs/current", function(d) { root.scraperStatus = d })
    getJson("/api/v1/stats", function(d) { root.stats = d })
    getJson("/api/v1/scrape-runs?limit=25", function(d) { root.runs = d })
    if (root.rules.length === 0) fetchRules()
  }

  function reasonLabel(key) {
    var m = /^rule:(\d+)(:hidden)?$/.exec(key)
    if (m) {
      var name = "#" + m[1]
      for (var i = 0; i < rules.length; i++) if (rules[i].id === parseInt(m[1])) name = rules[i].value
      return (m[2] ? "hidden by filter " : "filter ") + name
    }
    var names = { title: "title", language: "language", workplace: "workplace", applicants: "too many applicants", location: "country", duplicate: "repost" }
    return names[key] || key
  }

  function reasonsText(map) {
    var parts = []
    for (var k in map) parts.push(reasonLabel(k) + ": " + map[k])
    return parts.join(" · ")
  }

  function runColor(run) {
    if (run.status === "ok") return run.parseErrors > 0 ? warnColor : okColor
    if (run.status === "running") return Color.accent
    if (run.status === "empty") return dimForeground
    return badColor
  }

  // ---- Plumbing -----------------------------------------------------------------------
  Component {
    id: processComponent
    Process {
      id: proc
      signal done(int code, string text)
      stdout: StdioCollector { id: out; waitForEnd: true }
      onExited: function(code) { proc.done(code, String(out.text || "")) }
    }
  }

  FileView {
    id: settingsFile
    path: root.settingsPath
    watchChanges: false
    atomicWrites: true
    printErrors: false
    onLoaded: root.loadSettingsFromText(text())
    onLoadFailed: root.loadSettingsFromText("")
  }

  // Background refresh while the panel is closed; also re-reads notification filters.
  Timer {
    interval: 120000
    repeat: true
    running: root.hasUrl && !root.opened
    onTriggered: { root.refresh(); root.fetchServerSettings() }
  }
  Timer { id: scrapeRefreshTimer; interval: 90000; onTriggered: root.refresh() }
  Timer { id: flashTimer; interval: 6000; onTriggered: root.flash = "" }
  Timer { id: confirmDeleteTimer; interval: 5000; onTriggered: root.confirmDelete = "" }
  Timer { id: searchDebounce; interval: 400; onTriggered: root.fetchList() }

  Component {
    id: jobnatorIcon
    Text { text: "J"; font.family: root.contentFontFamily; font.pixelSize: Style.space(24); font.bold: true; color: Color.accent }
  }

  KeyboardPanel {
    id: panel
    anchorItem: root.anchorItem
    owner: root.barIdentity
    bar: root.bar
    open: root.opened
    focusTarget: keyCatcher

    contentWidth: panel.fittedContentWidth(Style.space(540))
    contentHeight: panel.fittedContentHeight(panelColumn.implicitHeight, Style.space(760))

    PanelKeyCatcher {
      id: keyCatcher
      anchors.fill: parent
      onCloseRequested: root.close()
      onTabRequested: function(direction) { root.switchPanel(direction) }

      Column {
        id: panelColumn
        width: parent.width
        spacing: Style.space(10)

        PanelHero {
          width: parent.width
          iconComponent: jobnatorIcon
          title: "Jobnator"
          meta: root.hasUrl
            ? (root.jobCount + " new jobs" + (root.scraperPaused ? " · ⏸ paused" : "") + " · " + root.apiUrl.replace(/^https?:\/\//, "").substring(0, 28))
            : "not connected"
          foreground: root.contentForeground
          fontFamily: root.contentFontFamily
        }

        PanelSeparator { foreground: root.contentForeground }

        // ===== Connection ==================================================
        Column {
          width: parent.width
          visible: root.setupMode || !root.hasUrl
          spacing: Style.space(8)

          Note { width: parent.width; color: root.dimForeground; text: "Paste the pairing link (jobnator://pair?…), or the server URL and the API token." }
          Field { width: parent.width; placeholder: "Server URL or jobnator://pair?…"; value: root.urlDraft; onEdited: function(t) { root.urlDraft = t } onAccepted: root.testAndConnect() }
          Field { width: parent.width; placeholder: "API token"; secret: true; value: root.tokenDraft; onEdited: function(t) { root.tokenDraft = t } onAccepted: root.testAndConnect() }
          Note { visible: root.statusError !== ""; width: parent.width; text: root.statusError; color: root.badColor; font.bold: true }
          Row {
            spacing: Style.space(8)
            Button { text: root.isTesting ? "Connecting…" : "Connect"; bordered: true; accent: Color.accent; onClicked: root.testAndConnect() }
            Button { visible: root.hasUrl; text: "Cancel"; onClicked: { root.statusError = ""; root.setupMode = false } }
          }
        }

        // ===== Main ========================================================
        Column {
          width: parent.width
          visible: root.hasUrl && !root.setupMode
          spacing: Style.space(10)

          // Top navigation
          Row {
            width: parent.width
            spacing: Style.space(6)
            Repeater {
              model: [{ value: "jobs", label: "Jobs" }, { value: "filters", label: "Filters" }, { value: "searches", label: "Searches" },
                      { value: "activity", label: "Activity" }, { value: "settings", label: "Settings" }]
              Button {
                text: modelData.label
                selected: root.activeTab === modelData.value || (modelData.value === "jobs" && root.activeTab === "detail")
                bordered: true
                onClicked: root.activeTab = modelData.value
              }
            }
          }

          Note { visible: root.flash !== ""; width: parent.width; text: root.flash; color: root.warnColor }

          // ----- Jobs list -------------------------------------------------
          Column {
            width: parent.width
            visible: root.activeTab === "jobs"
            spacing: Style.space(8)

            Row {
              spacing: Style.space(6)
              Button { text: root.isScraping ? "Searching…" : "🚀 Search now"; bordered: true; accent: Color.accent; onClicked: root.triggerScrape() }
              Button { text: root.loadingJobs ? "…" : "↻ Refresh"; onClicked: root.refresh() }
              Button { text: (root.showFilters ? "▾" : "▸") + " Filters"; selected: root.languageFilter !== "" || root.workplaceFilter !== "" || root.sourceFilter !== ""; onClicked: root.showFilters = !root.showFilters }
              Button { text: "🗑 Clear"; onClicked: root.clearJobs(false) }
            }

            Flow {
              width: parent.width
              spacing: Style.space(6)
              Repeater {
                model: root.statusTabs
                Button {
                  text: modelData.label + " (" + (root.counts[modelData.value] || 0) + ")"
                  selected: root.statusTab === modelData.value
                  onClicked: root.statusTab = modelData.value
                }
              }
            }

            Field { width: parent.width; placeholder: "Search title, company or location"; value: root.searchText; onEdited: function(t) { root.searchText = t; searchDebounce.restart() } }

            Column {
              width: parent.width
              visible: root.showFilters
              spacing: Style.space(6)

              Chips {
                width: parent.width
                options: root.sortOptions
                values: [root.sortBy]
                onPicked: function(v) { root.sortBy = v; root.persistSettings() }
              }
              Chips {
                width: parent.width
                options: [{ value: "", label: "Any language" }].concat(root.languageOptions)
                values: [root.languageFilter]
                onPicked: function(v) { root.languageFilter = v; root.persistSettings() }
              }
              Chips {
                width: parent.width
                options: [{ value: "", label: "Any workplace" }].concat(root.workplaceOptions)
                values: [root.workplaceFilter]
                onPicked: function(v) { root.workplaceFilter = v; root.persistSettings() }
              }
              Chips {
                width: parent.width
                options: [{ value: "", label: "Any board" }].concat(root.sourceOptions)
                values: [root.sourceFilter]
                onPicked: function(v) { root.sourceFilter = v; root.persistSettings() }
              }
            }

            ListView {
              id: jobsList
              width: parent.width
              height: Style.space(root.showFilters ? 300 : 410)
              clip: true
              spacing: Style.space(8)
              model: jobsModel
              ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }
              footer: Text {
                width: jobsList.width
                topPadding: Style.space(8)
                text: "Click: open on the board · Right click: applied · Middle click: dismiss"
                color: root.dimForeground
                font.pixelSize: Style.space(10)
                horizontalAlignment: Text.AlignHCenter
              }

              delegate: BorderSurface {
                id: jobCard
                // Captured here because inside the badges Repeater `model` means the Repeater's own model.
                readonly property int cardJobId: model.jobId
                readonly property string cardUrl: model.url
                readonly property string cardStatus: model.status
                readonly property string cardWorkplace: model.workplace
                readonly property string cardLanguage: model.language
                readonly property string cardSource: model.source
                readonly property bool cardEasyApply: model.easyApply
                readonly property int cardApplicants: model.applicants
                readonly property int cardScore: model.score
                readonly property string cardWhen: model.when

                width: jobsList.width
                height: cardContent.implicitHeight + Style.space(20)
                radius: Style.cornerRadius
                color: jobMouse.containsMouse ? Qt.rgba(1, 1, 1, 0.08) : Qt.rgba(1, 1, 1, 0.04)
                border.color: model.status === "new" ? Color.accent : Qt.rgba(1, 1, 1, 0.08)
                border.width: 1
                opacity: model.status === "dismissed" ? 0.6 : 1.0

                MouseArea {
                  id: jobMouse
                  anchors.fill: parent
                  hoverEnabled: true
                  acceptedButtons: Qt.LeftButton | Qt.RightButton | Qt.MiddleButton
                  cursorShape: Qt.PointingHandCursor
                  onClicked: function(mouse) {
                    if (mouse.button === Qt.RightButton) root.setStatus(jobCard.cardJobId, jobCard.cardStatus === "applied" ? "seen" : "applied")
                    else if (mouse.button === Qt.MiddleButton) root.setStatus(jobCard.cardJobId, "dismissed")
                    else root.openAndMarkSeen(jobCard.cardUrl, jobCard.cardJobId, jobCard.cardStatus)
                  }
                }

                Column {
                  id: cardContent
                  anchors.left: parent.left
                  anchors.right: parent.right
                  anchors.top: parent.top
                  anchors.margins: Style.space(10)
                  spacing: Style.space(4)

                  Text {
                    width: parent.width
                    text: (model.status === "new" ? "● " : "") + model.title
                    font.family: root.contentFontFamily
                    font.pixelSize: Style.font.title
                    font.bold: true
                    font.strikeout: model.status === "applied"
                    color: root.contentForeground
                    elide: Text.ElideRight
                  }
                  Text {
                    width: parent.width
                    text: model.company + (model.location ? " • " + model.location : "")
                    font.family: root.contentFontFamily
                    font.pixelSize: Style.font.bodySmall
                    color: root.dimForeground
                    elide: Text.ElideRight
                  }
                  Flow {
                    width: parent.width
                    spacing: Style.space(6)
                    Repeater {
                      model: [
                        root.labelOf(root.workplaceOptions, jobCard.cardWorkplace),
                        root.flag(jobCard.cardLanguage),
                        root.labelOf(root.sourceOptions, jobCard.cardSource),
                        jobCard.cardEasyApply ? "⚡ Easy Apply" : "",
                        root.applicantsText(jobCard.cardApplicants),
                        jobCard.cardScore > 0 ? jobCard.cardScore + "% match" : "",
                        jobCard.cardWhen
                      ].filter(function(s) { return s !== "" && s !== "unknown" })
                      Rectangle {
                        width: chip.implicitWidth + Style.space(10)
                        height: Style.space(16)
                        radius: Style.space(3)
                        color: Qt.rgba(1, 1, 1, 0.06)
                        Text { id: chip; anchors.centerIn: parent; text: modelData; font.pixelSize: Style.space(9); color: root.contentForeground }
                      }
                    }
                  }
                  Row {
                    spacing: Style.space(6)
                    Button { text: "Details"; onClicked: root.openDetail(jobCard.cardJobId) }
                    Button { text: jobCard.cardStatus === "saved" ? "★ Saved" : "☆ Save"; selected: jobCard.cardStatus === "saved"; onClicked: root.setStatus(jobCard.cardJobId, jobCard.cardStatus === "saved" ? "seen" : "saved") }
                    Button { text: "✓ Applied"; selected: jobCard.cardStatus === "applied"; onClicked: root.setStatus(jobCard.cardJobId, jobCard.cardStatus === "applied" ? "seen" : "applied") }
                    Button {
                      text: jobCard.cardStatus === "dismissed" || jobCard.cardStatus === "hidden" ? "↺ Restore" : "✕ Dismiss"
                      onClicked: root.setStatus(jobCard.cardJobId, jobCard.cardStatus === "dismissed" || jobCard.cardStatus === "hidden" ? "new" : "dismissed")
                    }
                  }
                }
              }

              Text {
                anchors.centerIn: parent
                visible: jobsList.count === 0 && !root.loadingJobs
                text: "No jobs here."
                color: root.dimForeground
                font.family: root.contentFontFamily
                font.pixelSize: Style.font.body
              }
            }
          }

          // ----- Job detail ------------------------------------------------
          Column {
            width: parent.width
            visible: root.activeTab === "detail" && root.detail !== null
            spacing: Style.space(8)

            Row {
              spacing: Style.space(6)
              Button { text: "← Back"; onClicked: root.activeTab = "jobs" }
              Button { text: "↗ Open on " + (root.detail ? root.labelOf(root.sourceOptions, root.detail.job.source) : ""); bordered: true; accent: Color.accent; onClicked: root.openJob(root.detail.job.url, root.detail.job.id, false) }
            }

            Text {
              width: parent.width
              text: root.detail ? root.detail.job.title : ""
              wrapMode: Text.WordWrap
              font.family: root.contentFontFamily
              font.pixelSize: Style.font.heading
              font.bold: true
              color: root.contentForeground
            }
            Note { width: parent.width; color: root.dimForeground; text: root.detail ? root.detail.job.company + " • " + root.detail.job.location : "" }
            Note {
              width: parent.width
              color: root.contentForeground
              text: root.detail ? [
                root.labelOf(root.statusTabs, root.detail.job.status),
                root.labelOf(root.workplaceOptions, root.detail.job.workplaceType),
                root.flag(root.detail.job.language),
                root.detail.job.isEasyApply ? "⚡ Easy Apply" : "",
                root.applicantsText(root.detail.job.applicantCount),
                root.detail.job.matchScore > 0 ? root.detail.job.matchScore + "% match" : "",
                root.detail.job.employmentType,
                root.detail.job.postedAt ? "posted " + root.ago(root.detail.job.postedAt) : "",
                root.detail.job.duplicateOfJobId ? "↺ repost" : ""
              ].filter(function(s) { return s !== "" && s !== "unknown" }).join("  ·  ") : ""
            }

            Row {
              spacing: Style.space(6)
              Button { text: root.detail && root.detail.job.status === "saved" ? "★ Saved" : "☆ Save"; selected: root.detail ? root.detail.job.status === "saved" : false; onClicked: root.setStatus(root.detail.job.id, root.detail.job.status === "saved" ? "seen" : "saved") }
              Button { text: "✓ Applied"; selected: root.detail ? root.detail.job.status === "applied" : false; onClicked: root.setStatus(root.detail.job.id, root.detail.job.status === "applied" ? "seen" : "applied") }
              Button {
                readonly property bool gone: root.detail ? (root.detail.job.status === "dismissed" || root.detail.job.status === "hidden") : false
                text: gone ? "↺ Restore" : "✕ Dismiss"
                onClicked: root.setStatus(root.detail.job.id, gone ? "new" : "dismissed")
              }
              Button { text: "🚫 Block company"; onClicked: root.blockFromDetail("company", "") }
            }

            Row {
              width: parent.width
              spacing: Style.space(6)
              Field { width: parent.width - blockWordButton.width - Style.space(6); placeholder: "Word to block in titles"; value: root.blockWordDraft; onEdited: function(t) { root.blockWordDraft = t } }
              Button { id: blockWordButton; text: "Block word"; onClicked: { if (root.blockWordDraft.trim() !== "") root.blockFromDetail("title", root.blockWordDraft.trim()) } }
            }
            Row {
              width: parent.width
              spacing: Style.space(6)
              Field { width: parent.width - saveNoteButton.width - Style.space(6); placeholder: "Note: contacts, salary, interview dates…"; value: root.noteDraft; onEdited: function(t) { root.noteDraft = t } onAccepted: root.saveNote() }
              Button { id: saveNoteButton; text: "Save note"; onClicked: root.saveNote() }
            }

            Flickable {
              width: parent.width
              height: Style.space(300)
              clip: true
              contentHeight: descriptionText.implicitHeight
              ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }
              Text {
                id: descriptionText
                width: parent.width - Style.space(10)
                text: root.detail ? root.highlighted(root.detail.description) : ""
                textFormat: Text.StyledText
                wrapMode: Text.WordWrap
                color: root.contentForeground
                font.family: root.contentFontFamily
                font.pixelSize: Style.font.body
                lineHeight: 1.25
              }
            }
          }

          // ----- Filters (rules) -------------------------------------------
          Flickable {
            width: parent.width
            height: Style.space(540)
            visible: root.activeTab === "filters"
            clip: true
            contentHeight: filtersColumn.implicitHeight
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }

            Column {
              id: filtersColumn
              width: parent.width - Style.space(10)
              spacing: Style.space(8)

              PanelSectionHeader { text: "New filter"; foreground: root.contentForeground }
              Chips { width: parent.width; options: root.targetOptions; values: [root.ruleDraft.target]; onPicked: function(v) { root.setRuleDraft("target", v) } }
              Chips { width: parent.width; options: root.matchOptions; values: [root.ruleDraft.matchType]; onPicked: function(v) { root.setRuleDraft("matchType", v) } }
              Chips { width: parent.width; options: root.actionOptions; values: [root.ruleDraft.action]; onPicked: function(v) { root.setRuleDraft("action", v) } }
              Note {
                width: parent.width
                color: root.dimForeground
                text: root.ruleDraft.action === "drop" ? "Drop: the job is never saved."
                    : root.ruleDraft.action === "hide" ? "Hide: the job goes to the Hidden list, without notification."
                    : "Always allow: the job skips every other filter."
              }
              Chips {
                width: parent.width
                options: [{ value: "0", label: "All searches" }].concat(root.profiles.map(function(p) { return { value: String(p.id), label: p.name } }))
                values: [String(root.ruleDraft.profileId || 0)]
                onPicked: function(v) { root.setRuleDraft("profileId", v === "0" ? null : parseInt(v)) }
              }
              Field { width: parent.width; placeholder: "Text, e.g. BairesDev, suporte, ^Senior"; value: root.ruleDraft.value; onEdited: function(t) { root.setRuleDraft("value", t) } onAccepted: root.addRule() }
              Row {
                spacing: Style.space(6)
                Button { text: "+ Add filter"; bordered: true; accent: Color.accent; onClicked: root.addRule() }
                Button { text: "Test on recent jobs"; onClicked: root.testRule() }
              }
              Note { visible: root.ruleTestResult !== ""; width: parent.width; color: root.contentForeground; text: root.ruleTestResult }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Filters (" + root.rules.length + ")"; foreground: root.contentForeground }
              Note { visible: root.rules.length === 0; width: parent.width; color: root.dimForeground; text: "No filters yet." }

              Repeater {
                model: root.rules
                Row {
                  id: ruleRow
                  readonly property var rule: modelData
                  width: filtersColumn.width
                  spacing: Style.space(6)
                  Button { text: ruleRow.rule.enabled ? "ON" : "OFF"; bordered: true; accent: ruleRow.rule.enabled ? Color.accent : "transparent"; onClicked: root.toggleRule(ruleRow.rule) }
                  Button { text: "✕"; onClicked: root.deleteRule(ruleRow.rule.id) }
                  Column {
                    width: parent.width - Style.space(110)
                    anchors.verticalCenter: parent.verticalCenter
                    Text {
                      width: parent.width
                      text: ruleRow.rule.value
                      elide: Text.ElideRight
                      font.bold: true
                      font.pixelSize: Style.font.body
                      color: ruleRow.rule.enabled ? root.contentForeground : root.dimForeground
                    }
                    Text {
                      width: parent.width
                      elide: Text.ElideRight
                      font.pixelSize: Style.font.caption
                      color: root.dimForeground
                      text: root.labelOf(root.actionOptions, ruleRow.rule.action) + " · " + root.labelOf(root.targetOptions, ruleRow.rule.target) + " · " +
                            root.labelOf(root.matchOptions, ruleRow.rule.matchType) +
                            (ruleRow.rule.profileId ? " · " + root.profileName(ruleRow.rule.profileId) : "") + " · " + ruleRow.rule.hitCount + " hits"
                    }
                  }
                }
              }
            }
          }

          // ----- Searches (profiles) ---------------------------------------
          Flickable {
            width: parent.width
            height: Style.space(540)
            visible: root.activeTab === "searches"
            clip: true
            contentHeight: searchesColumn.implicitHeight
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }

            Column {
              id: searchesColumn
              width: parent.width - Style.space(10)
              spacing: Style.space(8)

              // List
              Column {
                width: parent.width
                visible: root.profileDraft === null
                spacing: Style.space(10)

                Button { text: "+ New search"; bordered: true; accent: Color.accent; onClicked: root.newProfile() }

                Repeater {
                  model: root.profiles
                  Column {
                    id: profileRow
                    readonly property var profile: modelData
                    width: searchesColumn.width
                    spacing: Style.space(4)

                    Text {
                      width: parent.width
                      text: profileRow.profile.name
                      font.bold: true
                      font.pixelSize: Style.font.title
                      color: profileRow.profile.enabled ? root.contentForeground : root.dimForeground
                      elide: Text.ElideRight
                    }
                    Note {
                      width: parent.width
                      color: root.dimForeground
                      text: profileRow.profile.keywords + " · " + profileRow.profile.location + " · " +
                            profileRow.profile.sources.map(function(s) { return root.labelOf(root.sourceOptions, s) }).join(", ") + " · " +
                            (profileRow.profile.workplaceTypes.length ? profileRow.profile.workplaceTypes.map(function(w) { return root.labelOf(root.workplaceOptions, w) }).join("/") : "any workplace") +
                            " · every " + profileRow.profile.intervalMinutes + " min"
                    }
                    Row {
                      spacing: Style.space(6)
                      Button { text: "▶ Run"; onClicked: root.triggerScrape(profileRow.profile.id) }
                      Button { text: profileRow.profile.enabled ? "ON" : "OFF"; bordered: true; accent: profileRow.profile.enabled ? Color.accent : "transparent"; onClicked: root.updateProfile(profileRow.profile, { enabled: !profileRow.profile.enabled }) }
                      Button { text: "✎ Edit"; onClicked: root.editProfile(profileRow.profile) }
                      Item { width: Style.space(4); height: 1 }
                      Repeater {
                        model: root.languageOptions
                        Button {
                          text: modelData.label
                          selected: (profileRow.profile.acceptedLanguages || []).indexOf(modelData.value) !== -1
                          onClicked: root.updateProfile(profileRow.profile, { acceptedLanguages: root.toggled(profileRow.profile.acceptedLanguages, modelData.value) })
                        }
                      }
                    }
                  }
                }
                Note { width: parent.width; color: root.dimForeground; text: "PT/EN/IT: job languages each search keeps (none selected = all)." }
              }

              // Edit form
              Column {
                width: parent.width
                visible: root.profileDraft !== null
                spacing: Style.space(8)

                PanelSectionHeader { text: root.profileDraft && root.profileDraft.id === 0 ? "New search" : "Edit search"; foreground: root.contentForeground }
                Field { width: parent.width; label: "Name"; labelColor: root.dimForeground; value: root.profileDraft ? root.profileDraft.name : ""; onEdited: function(t) { root.setProfileDraft("name", t) } }
                Field { width: parent.width; label: "Keywords (LinkedIn syntax, e.g. C# OR .NET OR Backend)"; labelColor: root.dimForeground; value: root.profileDraft ? root.profileDraft.keywords : ""; onEdited: function(t) { root.setProfileDraft("keywords", t) } }
                Field { width: parent.width; label: "Location (e.g. Brazil, Italy, Milano)"; labelColor: root.dimForeground; value: root.profileDraft ? root.profileDraft.location : ""; onEdited: function(t) { root.setProfileDraft("location", t) } }

                Note { color: root.dimForeground; text: "Job boards" }
                Chips { width: parent.width; options: root.sourceOptions; values: root.profileDraft ? root.profileDraft.sources : []; onPicked: function(v) { root.setProfileDraft("sources", root.toggled(root.profileDraft.sources, v)) } }
                Note { color: root.dimForeground; text: "Workplace (none = any)" }
                Chips { width: parent.width; options: root.workplaceOptions; values: root.profileDraft ? root.profileDraft.workplaceTypes : []; onPicked: function(v) { root.setProfileDraft("workplaceTypes", root.toggled(root.profileDraft.workplaceTypes, v)) } }
                Note { color: root.dimForeground; text: "Job languages (none = all)" }
                Chips { width: parent.width; options: root.languageOptions; values: root.profileDraft ? root.profileDraft.acceptedLanguages : []; onPicked: function(v) { root.setProfileDraft("acceptedLanguages", root.toggled(root.profileDraft.acceptedLanguages, v)) } }

                Field { width: parent.width; label: "Title must contain (comma separated, empty = any)"; labelColor: root.dimForeground; value: root.titleTermsDraft; onEdited: function(t) { root.titleTermsDraft = t } }
                Row {
                  width: parent.width
                  spacing: Style.space(8)
                  Field { width: (parent.width - Style.space(16)) / 3; label: "Max applicants"; labelColor: root.dimForeground; value: root.profileDraft && root.profileDraft.maxApplicants !== null ? String(root.profileDraft.maxApplicants) : ""; onEdited: function(t) { root.setProfileDraft("maxApplicants", root.intOrNull(t)) } }
                  Field { width: (parent.width - Style.space(16)) / 3; label: "Interval (min)"; labelColor: root.dimForeground; value: root.profileDraft ? String(root.profileDraft.intervalMinutes) : ""; onEdited: function(t) { root.setProfileDraft("intervalMinutes", root.intOrNull(t) || 30) } }
                  Field { width: (parent.width - Style.space(16)) / 3; label: "Result pages"; labelColor: root.dimForeground; value: root.profileDraft ? String(root.profileDraft.maxPages) : ""; onEdited: function(t) { root.setProfileDraft("maxPages", root.intOrNull(t) || 1) } }
                }
                Toggle { width: parent.width; label: "Enabled"; checked: root.profileDraft ? root.profileDraft.enabled : false; onClicked: root.setProfileDraft("enabled", !root.profileDraft.enabled) }

                Row {
                  spacing: Style.space(6)
                  Button { text: "Save"; bordered: true; accent: Color.accent; onClicked: root.saveProfile() }
                  Button { text: "Cancel"; onClicked: root.profileDraft = null }
                  Item { width: Style.space(20); height: 1 }
                  Button { visible: root.profileDraft ? root.profileDraft.id !== 0 : false; text: "Delete search"; accent: root.badColor; bordered: true; onClicked: root.deleteProfile(root.profileDraft.id) }
                }
              }
            }
          }

          // ----- Activity --------------------------------------------------
          Flickable {
            width: parent.width
            height: Style.space(540)
            visible: root.activeTab === "activity"
            clip: true
            contentHeight: activityColumn.implicitHeight
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }

            Column {
              id: activityColumn
              width: parent.width - Style.space(10)
              spacing: Style.space(8)

              Row {
                spacing: Style.space(8)
                Text {
                  anchors.verticalCenter: parent.verticalCenter
                  font.bold: true
                  font.pixelSize: Style.font.title
                  color: !root.scraperStatus ? root.dimForeground : root.scraperStatus.isRunning ? Color.accent : root.scraperStatus.isPaused ? root.warnColor : root.okColor
                  text: !root.scraperStatus ? "…" : root.scraperStatus.isRunning ? "● Searching now" : root.scraperStatus.isPaused ? "⏸ Paused" : "● Idle"
                }
                Button { text: "🚀 Search now"; onClicked: root.triggerScrape() }
                Button { text: "↻"; onClicked: root.fetchActivity() }
              }
              Note {
                width: parent.width
                color: root.dimForeground
                text: !root.scraperStatus ? "" :
                      (root.scraperStatus.lastRun ? "Last search " + root.ago(root.scraperStatus.lastRun.startedAt) : "No searches yet") +
                      (root.scraperStatus.nextRunAt && !root.scraperStatus.isRunning ? " · next " + root.until(root.scraperStatus.nextRunAt) : "")
              }

              Row {
                visible: root.stats !== null
                spacing: Style.space(16)
                Repeater {
                  model: root.stats ? [
                    { label: "new (24h)", value: root.stats.newLast24h }, { label: "searches (24h)", value: root.stats.runsLast24h },
                    { label: "saved", value: root.stats.statusCounts.saved }, { label: "applied", value: root.stats.statusCounts.applied }] : []
                  Column {
                    Text { text: modelData.value; font.bold: true; font.pixelSize: Style.font.display; color: root.contentForeground }
                    Text { text: modelData.label; font.pixelSize: Style.font.caption; color: root.dimForeground }
                  }
                }
              }

              PanelSectionHeader { visible: root.stats !== null; text: "Why jobs were filtered (7 days)"; foreground: root.contentForeground }
              Note { visible: root.stats !== null; width: parent.width; color: root.contentForeground; text: root.stats ? (root.reasonsText(root.stats.filterReasons) || "Nothing filtered.") : "" }

              PanelSectionHeader { visible: root.stats !== null; text: "Top companies"; foreground: root.contentForeground }
              Note {
                visible: root.stats !== null
                width: parent.width
                color: root.contentForeground
                text: root.stats ? root.stats.topCompanies.map(function(c) { return c.company + " (" + c.count + ")" }).join(" · ") : ""
              }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Recent searches"; foreground: root.contentForeground }
              Repeater {
                model: root.runs
                Column {
                  id: runRow
                  readonly property var run: modelData
                  width: activityColumn.width
                  spacing: Style.space(2)
                  Text {
                    width: parent.width
                    elide: Text.ElideRight
                    font.pixelSize: Style.font.body
                    color: root.runColor(runRow.run)
                    text: "● " + root.labelOf(root.sourceOptions, runRow.run.source) + " · " + (runRow.run.profileName || "—") + " · " + runRow.run.status + " · " + root.ago(runRow.run.startedAt)
                  }
                  Note {
                    width: parent.width
                    color: root.dimForeground
                    text: runRow.run.cardsFound + " found · " + runRow.run["new"] + " new · " + runRow.run.skipped + " known" +
                          (runRow.run.parseErrors > 0 ? " · " + runRow.run.parseErrors + " parse errors" : "") +
                          (root.reasonsText(runRow.run.filteredByReason) !== "" ? " · " + root.reasonsText(runRow.run.filteredByReason) : "") +
                          (runRow.run.errorMessage ? " · " + runRow.run.errorMessage : "")
                  }
                }
              }
            }
          }

          // ----- Settings --------------------------------------------------
          Flickable {
            width: parent.width
            height: Style.space(540)
            visible: root.activeTab === "settings"
            clip: true
            contentHeight: settingsColumn.implicitHeight
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }

            Column {
              id: settingsColumn
              width: parent.width - Style.space(10)
              spacing: Style.space(8)

              Toggle {
                width: parent.width
                label: "⏸ Pause searches"
                description: "Stops scheduled searches and lets the database sleep. \"Search now\" still works."
                checked: root.scraperPaused
                onClicked: root.setPaused(!root.scraperPaused)
              }
              Toggle {
                width: parent.width
                label: "Auto-open new jobs in the browser"
                description: "Only jobs that pass the notification filters below."
                checked: root.autoOpen
                onClicked: { root.autoOpen = !root.autoOpen; root.persistSettings() }
              }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Which jobs notify (nothing selected = no restriction)"; foreground: root.contentForeground }

              Note { color: root.dimForeground; text: "Languages" }
              Chips { width: parent.width; options: root.languageOptions; values: root.settingsDraft ? root.settingsDraft.notifyLanguages : []; onPicked: function(v) { root.setDraft("notifyLanguages", root.toggled(root.settingsDraft.notifyLanguages, v)) } }
              Note { color: root.dimForeground; text: "Workplace" }
              Chips { width: parent.width; options: root.workplaceOptions; values: root.settingsDraft ? root.settingsDraft.notifyWorkplaceTypes : []; onPicked: function(v) { root.setDraft("notifyWorkplaceTypes", root.toggled(root.settingsDraft.notifyWorkplaceTypes, v)) } }
              Note { color: root.dimForeground; text: "Job boards" }
              Chips { width: parent.width; options: root.sourceOptions; values: root.settingsDraft ? root.settingsDraft.notifySources : []; onPicked: function(v) { root.setDraft("notifySources", root.toggled(root.settingsDraft.notifySources, v)) } }
              Row {
                width: parent.width
                spacing: Style.space(8)
                Field { width: (parent.width - Style.space(8)) / 2; label: "Minimum match (%)"; labelColor: root.dimForeground; value: root.settingsDraft ? String(root.settingsDraft.notifyMinMatchScore) : ""; onEdited: function(t) { root.setDraft("notifyMinMatchScore", Math.min(100, root.intOrNull(t) || 0)) } }
                Field { width: (parent.width - Style.space(8)) / 2; label: "Max applicants (empty = any)"; labelColor: root.dimForeground; value: root.settingsDraft && root.settingsDraft.notifyMaxApplicants !== null ? String(root.settingsDraft.notifyMaxApplicants) : ""; onEdited: function(t) { root.setDraft("notifyMaxApplicants", root.intOrNull(t)) } }
              }
              Toggle { width: parent.width; label: "Only Easy Apply jobs"; checked: root.settingsDraft ? root.settingsDraft.notifyEasyApplyOnly : false; onClicked: root.setDraft("notifyEasyApplyOnly", !root.settingsDraft.notifyEasyApplyOnly) }
              Note { color: root.dimForeground; text: "Phone notifications" }
              Chips { width: parent.width; options: root.modeOptions; values: root.settingsDraft ? [root.settingsDraft.notificationMode] : []; onPicked: function(v) { root.setDraft("notificationMode", v) } }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Quiet hours (HH:mm, empty = off)"; foreground: root.contentForeground }
              Row {
                width: parent.width
                spacing: Style.space(8)
                Field { width: (parent.width - Style.space(16)) / 4; label: "From"; labelColor: root.dimForeground; placeholder: "23:00"; value: root.settingsDraft && root.settingsDraft.quietHoursStart ? root.settingsDraft.quietHoursStart : ""; onEdited: function(t) { root.setDraft("quietHoursStart", t.trim() === "" ? null : t.trim()) } }
                Field { width: (parent.width - Style.space(16)) / 4; label: "To"; labelColor: root.dimForeground; placeholder: "08:00"; value: root.settingsDraft && root.settingsDraft.quietHoursEnd ? root.settingsDraft.quietHoursEnd : ""; onEdited: function(t) { root.setDraft("quietHoursEnd", t.trim() === "" ? null : t.trim()) } }
                Field { width: (parent.width - Style.space(16)) / 2; label: "Time zone"; labelColor: root.dimForeground; placeholder: "America/Sao_Paulo"; value: root.settingsDraft ? root.settingsDraft.timeZone : ""; onEdited: function(t) { root.setDraft("timeZone", t.trim()) } }
              }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Jobs"; foreground: root.contentForeground }
              Field { width: parent.width; label: "Your skills (comma separated): highlighted in descriptions and used for the match %"; labelColor: root.dimForeground; value: root.skillsDraft; onEdited: function(t) { root.skillsDraft = t } }
              Row {
                width: parent.width
                spacing: Style.space(8)
                Field { width: (parent.width - Style.space(8)) / 2; label: "Keep jobs for (days)"; labelColor: root.dimForeground; value: root.settingsDraft ? String(root.settingsDraft.retentionDays) : ""; onEdited: function(t) { root.setDraft("retentionDays", root.intOrNull(t) || 1) } }
                Field { width: (parent.width - Style.space(8)) / 2; label: "Alert after N failed searches"; labelColor: root.dimForeground; value: root.settingsDraft ? String(root.settingsDraft.healthAlertThreshold) : ""; onEdited: function(t) { root.setDraft("healthAlertThreshold", root.intOrNull(t) || 3) } }
              }

              Button { text: "Save settings"; bordered: true; accent: Color.accent; onClicked: root.saveSettings() }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Delete jobs"; foreground: root.contentForeground }
              Note { width: parent.width; color: root.dimForeground; text: "Removes the jobs found so far. They are remembered, so they won't come back in the next searches." }
              Row {
                spacing: Style.space(6)
                Button {
                  text: root.confirmDelete === "some" ? "Click again to confirm" : "🗑 Delete jobs (keep saved and applied)"
                  bordered: true
                  accent: root.badColor
                  onClicked: { if (root.confirmDelete === "some") root.clearJobs(false); else { root.confirmDelete = "some"; confirmDeleteTimer.restart() } }
                }
                Button {
                  text: root.confirmDelete === "all" ? "Click again to confirm" : "Delete everything"
                  bordered: true
                  accent: root.badColor
                  onClicked: { if (root.confirmDelete === "all") root.clearJobs(true); else { root.confirmDelete = "all"; confirmDeleteTimer.restart() } }
                }
              }

              PanelSeparator { foreground: root.contentForeground }
              PanelSectionHeader { text: "Server"; foreground: root.contentForeground }
              Note { width: parent.width; color: root.dimForeground; text: root.apiUrl }
              Button { text: "⚙ Change server / token"; onClicked: { root.urlDraft = root.apiUrl; root.tokenDraft = root.apiToken; root.statusError = ""; root.setupMode = true } }
            }
          }
        }
      }
    }
  }
}
