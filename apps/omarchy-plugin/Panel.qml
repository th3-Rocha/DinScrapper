import QtQuick
import QtQuick.Controls
import Quickshell
import Quickshell.Io
import qs.Commons
import qs.Ui

// Jobnator v2 panel: talks to /api/v1 with the API token (Authorization: Bearer).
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

  // ---- i18n (en / pt-BR / it): the language chosen in the server settings, else the system locale
  readonly property string lang: {
    var l = ((serverSettings && serverSettings.language) || Qt.locale().name).toLowerCase()
    return l.indexOf("pt") === 0 ? "pt" : (l.indexOf("it") === 0 ? "it" : "en")
  }
  readonly property var strings: ({
    en: { pause: "Pause searches", pauseHint: "Stops scheduled searches and lets the database sleep. \"Search now\" still works.", paused: "paused", jobLanguages: "Job languages per search (none selected = all)", on: "ON", off: "OFF", notConnected: "not connected", newJobs: "new jobs", connectHint: "Paste the pairing link, or the server URL and API token.", serverUrl: "Server URL", token: "API token", connect: "Connect", testing: "Connecting…", cancel: "Cancel", connectError: "Could not connect: check the URL and token.", scrape: "Search now", scraping: "Searching…", refresh: "Refresh", clear: "Clear", server: "Server", tabNew: "New", tabSaved: "Saved", tabApplied: "Applied", tabAll: "Inbox", tabSettings: "Settings", all: "All", empty: "No jobs here.", autoOpen: "Auto-open new jobs in the browser", autoOpenHint: "Uses the same filters as your phone notifications.", searches: "Searches", runNow: "Run", hint: "Click: open · Right click: applied · Middle click: dismiss", remote: "Remote", hybrid: "Hybrid", onSite: "On-site", unknown: "—", applicants: "applicants" },
    pt: { pause: "Pausar buscas", pauseHint: "Para as buscas automáticas e deixa o banco dormir. \"Buscar agora\" continua funcionando.", paused: "pausado", jobLanguages: "Idiomas das vagas em cada busca (nenhum marcado = todos)", on: "ON", off: "OFF", notConnected: "desconectado", newJobs: "vagas novas", connectHint: "Cole o link de pareamento, ou a URL do servidor e o token da API.", serverUrl: "URL do servidor", token: "Token da API", connect: "Conectar", testing: "Conectando…", cancel: "Cancelar", connectError: "Não foi possível conectar: confira a URL e o token.", scrape: "Buscar agora", scraping: "Buscando…", refresh: "Atualizar", clear: "Limpar", server: "Servidor", tabNew: "Novas", tabSaved: "Salvas", tabApplied: "Candidatadas", tabAll: "Caixa", tabSettings: "Ajustes", all: "Todos", empty: "Nenhuma vaga aqui.", autoOpen: "Abrir vagas novas no navegador automaticamente", autoOpenHint: "Usa os mesmos filtros das notificações do celular.", searches: "Buscas", runNow: "Rodar", hint: "Clique: abrir · Botão direito: candidatei · Botão do meio: descartar", remote: "Remoto", hybrid: "Híbrido", onSite: "Presencial", unknown: "—", applicants: "candidatos" },
    it: { pause: "Metti in pausa le ricerche", pauseHint: "Ferma le ricerche automatiche e lascia dormire il database. \"Cerca ora\" continua a funzionare.", paused: "in pausa", jobLanguages: "Lingue delle offerte per ricerca (nessuna = tutte)", on: "ON", off: "OFF", notConnected: "non connesso", newJobs: "nuove offerte", connectHint: "Incolla il link di associazione, oppure l'URL del server e il token API.", serverUrl: "URL del server", token: "Token API", connect: "Connetti", testing: "Connessione…", cancel: "Annulla", connectError: "Connessione non riuscita: controlla URL e token.", scrape: "Cerca ora", scraping: "Ricerca…", refresh: "Aggiorna", clear: "Svuota", server: "Server", tabNew: "Nuove", tabSaved: "Salvate", tabApplied: "Candidature", tabAll: "In arrivo", tabSettings: "Impostazioni", all: "Tutte", empty: "Nessuna offerta qui.", autoOpen: "Apri automaticamente le nuove offerte nel browser", autoOpenHint: "Usa gli stessi filtri delle notifiche del telefono.", searches: "Ricerche", runNow: "Avvia", hint: "Clic: apri · Destro: candidato · Centrale: scarta", remote: "Da remoto", hybrid: "Ibrido", onSite: "In sede", unknown: "—", applicants: "candidati" }
  })
  function tr(key) { return (strings[lang] && strings[lang][key]) || strings.en[key] || key }

  // ---- State
  readonly property string settingsPath: Quickshell.env("HOME") + "/.config/jobnator/settings.json"
  property string apiUrl: ""
  property string apiToken: ""
  readonly property bool hasUrl: apiUrl !== "" && apiToken !== ""
  property bool setupMode: false
  property string urlDraft: ""
  property string tokenDraft: ""
  property string statusError: ""
  property bool isTesting: false
  property bool isScraping: false
  property bool loadingJobs: false
  property bool autoOpen: false
  property var serverSettings: null
  property var profiles: []

  property var seenJobMap: ({})
  property var allJobsRaw: []
  property string activeTab: "new"      // new | saved | applied | inbox | settings
  property string languageFilter: ""    // "" = all, or en | pt | it
  property string workplaceFilter: ""   // "" = all, or remote | hybrid | onSite

  readonly property int jobCount: { var c = 0; for (var i = 0; i < allJobsRaw.length; i++) if (allJobsRaw[i].status === "new") c++; return c }
  function countFor(tab) {
    var c = 0
    for (var i = 0; i < allJobsRaw.length; i++) if (matchesTab(allJobsRaw[i], tab)) c++
    return c
  }
  function matchesTab(j, tab) {
    if (tab === "new") return j.status === "new"
    if (tab === "saved") return j.status === "saved"
    if (tab === "applied") return j.status === "applied"
    if (tab === "inbox") return j.status === "new" || j.status === "seen"
    return false
  }

  ListModel { id: displayedModel }

  function rebuildDisplayed() {
    displayedModel.clear()
    if (activeTab === "settings") return
    for (var i = 0; i < allJobsRaw.length; i++) {
      var j = allJobsRaw[i]
      if (!matchesTab(j, activeTab)) continue
      if (languageFilter !== "" && j.language !== languageFilter) continue
      if (workplaceFilter !== "" && j.workplaceType !== workplaceFilter) continue
      displayedModel.append({
        jobId: j.id, title: j.title || "", company: j.company || "", location: j.location || "",
        url: j.url || "", status: j.status, workplace: j.workplaceType, language: j.language,
        source: j.source, easyApply: Boolean(j.isEasyApply), applicants: j.applicantCount === null ? -1 : j.applicantCount,
        score: j.matchScore || 0
      })
    }
  }

  onAllJobsRawChanged: rebuildDisplayed()
  onActiveTabChanged: rebuildDisplayed()
  onLanguageFilterChanged: rebuildDisplayed()
  onWorkplaceFilterChanged: rebuildDisplayed()

  function countWorkplace(type) {
    var c = 0
    for (var i = 0; i < allJobsRaw.length; i++) {
      var j = allJobsRaw[i]
      if (matchesTab(j, activeTab) && (languageFilter === "" || j.language === languageFilter) && j.workplaceType === type) c++
    }
    return c
  }

  function open() { root.controller.show(); root.refresh() }
  function close() { root.controller.hide() }
  function toggle() { if (root.opened) root.close(); else root.open() }
  function switchPanel(direction) {
    if (root.bar && typeof root.bar.switchPanelFrom === "function") return root.bar.switchPanelFrom(root.barIdentity, direction)
    return false
  }

  // ---- Persistence (~/.config/jobnator/settings.json)
  function loadSettingsFromText(text) {
    var parsed = {}
    try { parsed = JSON.parse(text || "{}") } catch (e) { parsed = {} }
    root.autoOpen = parsed.autoOpen === true || parsed.pluginAutoOpenChrome === true
    if (typeof parsed.languageFilter === "string") root.languageFilter = parsed.languageFilter
    if (typeof parsed.workplaceFilter === "string") root.workplaceFilter = parsed.workplaceFilter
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
      languageFilter: root.languageFilter, workplaceFilter: root.workplaceFilter
    }, null, 2) + "\n")
  }

  // ---- HTTP via curl (argument arrays: no shell, nothing is interpolated)
  function curlArgs(method, path, body) {
    var args = ["curl", "-s", "-f", "--max-time", "15", "-X", method,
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
    if (!url || !token) { root.statusError = tr("connectError"); return }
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
        root.statusError = tr("connectError")
      }
    })
  }

  function refresh() {
    if (!root.hasUrl) return
    root.loadingJobs = true
    run("GET", "/api/v1/jobs?status=new,seen,saved,applied&limit=100", undefined, function(code, text) {
      root.loadingJobs = false
      if (code !== 0) return
      try {
        var items = JSON.parse(text).items || []
        handleAutoOpen(items)
        root.allJobsRaw = []
        root.allJobsRaw = items
      } catch (e) {}
    })
  }

  function fetchServerSettings() {
    run("GET", "/api/v1/settings", undefined, function(code, text) {
      if (code === 0) try { root.serverSettings = JSON.parse(text) } catch (e) {}
    })
    run("GET", "/api/v1/profiles", undefined, function(code, text) {
      if (code === 0) try { root.profiles = JSON.parse(text) } catch (e) {}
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

  function setStatus(jobId, status) {
    run("PATCH", "/api/v1/jobs/" + jobId, { status: status }, function() { refresh() })
  }

  readonly property bool scraperPaused: serverSettings ? serverSettings.scraperPaused === true : false

  function setPaused(paused) {
    if (!root.serverSettings) return
    var body = JSON.parse(JSON.stringify(root.serverSettings))
    body.scraperPaused = paused
    run("PUT", "/api/v1/settings", body, function(code, text) {
      if (code === 0) try { root.serverSettings = JSON.parse(text) } catch (e) {}
    })
  }

  // Saves a search profile with some fields changed (the API expects the whole profile).
  function updateProfile(profile, changes) {
    var body = JSON.parse(JSON.stringify(profile))
    delete body.id
    delete body.createdAt
    for (var k in changes) body[k] = changes[k]
    run("PUT", "/api/v1/profiles/" + profile.id, body, function() { fetchServerSettings() })
  }

  function toggleProfileLanguage(profile, lang) {
    var langs = (profile.acceptedLanguages || []).slice()
    var i = langs.indexOf(lang)
    if (i === -1) langs.push(lang); else langs.splice(i, 1)
    updateProfile(profile, { acceptedLanguages: langs })
  }

  function triggerScrape(profileId) {
    if (!root.hasUrl || root.isScraping) return
    root.isScraping = true
    run("POST", "/api/v1/scrape-runs", { profileId: profileId === undefined ? null : profileId }, function() {
      root.isScraping = false
      scrapeRefreshTimer.restart()
    })
  }

  function clearJobs() {
    run("DELETE", "/api/v1/jobs", undefined, function() {
      root.seenJobMap = ({})
      refresh()
    })
  }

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

  // A triggered search takes a minute or two: refresh a bit later.
  Timer { id: scrapeRefreshTimer; interval: 90000; onTriggered: root.refresh() }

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

    contentWidth: panel.fittedContentWidth(Style.space(500))
    contentHeight: panel.fittedContentHeight(panelColumn.implicitHeight, Style.space(700))

    PanelKeyCatcher {
      id: keyCatcher
      anchors.fill: parent
      onCloseRequested: root.close()
      onTabRequested: function(direction) { root.switchPanel(direction) }

      Column {
        id: panelColumn
        width: parent.width
        spacing: Style.space(12)

        PanelHero {
          width: parent.width
          iconComponent: jobnatorIcon
          title: "Jobnator"
          meta: root.hasUrl
            ? (root.jobCount + " " + root.tr("newJobs") + (root.scraperPaused ? " · ⏸ " + root.tr("paused") : "") + " · " + root.apiUrl.replace(/^https?:\/\//, "").substring(0, 28))
            : root.tr("notConnected")
          foreground: root.contentForeground
          fontFamily: root.contentFontFamily
        }

        PanelSeparator { foreground: root.contentForeground }

        // ===== Connection
        Column {
          width: parent.width
          visible: root.setupMode || !root.hasUrl
          spacing: Style.space(8)

          Text {
            width: parent.width
            text: root.tr("connectHint")
            wrapMode: Text.WordWrap
            color: root.dimForeground
            font.family: root.contentFontFamily
            font.pixelSize: Style.font.bodySmall
          }
          TextField {
            width: parent.width
            placeholderText: root.tr("serverUrl") + " / jobnator://pair?…"
            text: root.urlDraft
            onTextChanged: root.urlDraft = text
            onAccepted: root.testAndConnect()
          }
          TextField {
            width: parent.width
            placeholderText: root.tr("token")
            echoMode: TextInput.Password
            text: root.tokenDraft
            onTextChanged: root.tokenDraft = text
            onAccepted: root.testAndConnect()
          }
          Text {
            visible: root.statusError !== ""
            width: parent.width
            text: root.statusError
            wrapMode: Text.WordWrap
            color: Color.urgent || "#f87171"
            font.pixelSize: Style.font.bodySmall
            font.bold: true
          }
          Row {
            spacing: Style.space(8)
            Button { text: root.isTesting ? root.tr("testing") : root.tr("connect"); bordered: true; accent: Color.accent; onClicked: root.testAndConnect() }
            Button { visible: root.hasUrl; text: root.tr("cancel"); onClicked: { root.statusError = ""; root.setupMode = false } }
          }
        }

        // ===== Dashboard
        Column {
          width: parent.width
          visible: root.hasUrl && !root.setupMode
          spacing: Style.space(10)

          Row {
            width: parent.width
            spacing: Style.space(6)
            Button { text: root.isScraping ? root.tr("scraping") : "🚀 " + root.tr("scrape"); bordered: true; accent: Color.accent; onClicked: root.triggerScrape() }
            Button { text: root.loadingJobs ? "…" : "↻ " + root.tr("refresh"); onClicked: root.refresh() }
            Button { text: "🗑 " + root.tr("clear"); onClicked: root.clearJobs() }
            Button { text: "⚙ " + root.tr("server"); onClicked: { root.urlDraft = root.apiUrl; root.tokenDraft = root.apiToken; root.statusError = ""; root.setupMode = true } }
          }

          Row {
            width: parent.width
            spacing: Style.space(6)
            Repeater {
              model: ["new", "inbox", "saved", "applied"]
              Button {
                readonly property string tabKey: modelData
                text: root.tr(tabKey === "new" ? "tabNew" : tabKey === "inbox" ? "tabAll" : tabKey === "saved" ? "tabSaved" : "tabApplied") + " (" + root.countFor(tabKey) + ")"
                selected: root.activeTab === tabKey
                onClicked: root.activeTab = tabKey
              }
            }
            Button { text: root.tr("tabSettings"); selected: root.activeTab === "settings"; onClicked: { root.activeTab = "settings"; root.fetchServerSettings() } }
          }

          Row {
            visible: root.activeTab !== "settings"
            spacing: Style.space(6)
            Repeater {
              model: ["", "pt", "en", "it"]
              Button {
                text: modelData === "" ? root.tr("all") : (modelData === "pt" ? "🇧🇷 PT" : modelData === "en" ? "🇬🇧 EN" : "🇮🇹 IT")
                selected: root.languageFilter === modelData
                onClicked: { root.languageFilter = modelData; root.persistSettings() }
              }
            }
          }

          // Remote / hybrid / on-site filter, with how many jobs each has in the current tab.
          Row {
            visible: root.activeTab !== "settings"
            spacing: Style.space(6)
            Repeater {
              model: ["", "remote", "hybrid", "onSite"]
              Button {
                text: modelData === "" ? root.tr("all") : (root.tr(modelData) + " (" + root.countWorkplace(modelData) + ")")
                selected: root.workplaceFilter === modelData
                onClicked: { root.workplaceFilter = modelData; root.persistSettings() }
              }
            }
          }

          // ---- Settings
          Column {
            width: parent.width
            visible: root.activeTab === "settings"
            spacing: Style.space(10)

            Row {
              spacing: Style.space(8)
              Button { text: root.autoOpen ? "ON" : "OFF"; bordered: true; accent: root.autoOpen ? Color.accent : "transparent"; onClicked: { root.autoOpen = !root.autoOpen; root.persistSettings() } }
              Text { anchors.verticalCenter: parent.verticalCenter; text: root.tr("autoOpen"); color: root.contentForeground; font.pixelSize: Style.font.bodySmall }
            }
            Text { width: parent.width; text: root.tr("autoOpenHint"); wrapMode: Text.WordWrap; color: root.dimForeground; font.pixelSize: Style.font.bodySmall }

            PanelSeparator { foreground: root.contentForeground }

            Row {
              spacing: Style.space(8)
              Button { text: root.scraperPaused ? root.tr("on") : root.tr("off"); bordered: true; accent: root.scraperPaused ? Color.accent : "transparent"; onClicked: root.setPaused(!root.scraperPaused) }
              Text { anchors.verticalCenter: parent.verticalCenter; text: "⏸ " + root.tr("pause"); color: root.contentForeground; font.pixelSize: Style.font.bodySmall }
            }
            Text { width: parent.width; text: root.tr("pauseHint"); wrapMode: Text.WordWrap; color: root.dimForeground; font.pixelSize: Style.font.bodySmall }

            PanelSeparator { foreground: root.contentForeground }

            Text { text: root.tr("searches"); font.bold: true; color: root.contentForeground; font.pixelSize: Style.font.title }
            Text { width: parent.width; text: root.tr("jobLanguages"); wrapMode: Text.WordWrap; color: root.dimForeground; font.pixelSize: Style.font.bodySmall }
            Repeater {
              model: root.profiles
              Column {
                id: profileRow
                readonly property var profile: modelData
                width: parent.width
                spacing: Style.space(4)

                Text {
                  width: parent.width
                  text: profileRow.profile.name + "  ·  " + profileRow.profile.sources.join(", ")
                  color: profileRow.profile.enabled ? root.contentForeground : root.dimForeground
                  font.pixelSize: Style.font.bodySmall
                  font.bold: true
                  elide: Text.ElideRight
                }
                Row {
                  spacing: Style.space(6)
                  Button { text: "▶ " + root.tr("runNow"); onClicked: root.triggerScrape(profileRow.profile.id) }
                  Button {
                    text: profileRow.profile.enabled ? root.tr("on") : root.tr("off")
                    bordered: true
                    accent: profileRow.profile.enabled ? Color.accent : "transparent"
                    onClicked: root.updateProfile(profileRow.profile, { enabled: !profileRow.profile.enabled })
                  }
                  Item { width: Style.space(6); height: 1 }
                  Repeater {
                    model: ["pt", "en", "it"]
                    Button {
                      text: modelData === "pt" ? "🇧🇷 PT" : modelData === "en" ? "🇬🇧 EN" : "🇮🇹 IT"
                      selected: (profileRow.profile.acceptedLanguages || []).indexOf(modelData) !== -1
                      onClicked: root.toggleProfileLanguage(profileRow.profile, modelData)
                    }
                  }
                }
              }
            }
          }

          // ---- Jobs
          ListView {
            id: jobsList
            visible: root.activeTab !== "settings"
            width: parent.width
            height: Style.space(430)
            clip: true
            spacing: Style.space(8)
            model: displayedModel
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }
            footer: Text { width: jobsList.width; topPadding: Style.space(8); text: root.tr("hint"); color: root.dimForeground; font.pixelSize: Style.space(10); horizontalAlignment: Text.AlignHCenter }

            delegate: BorderSurface {
              id: jobCard
              // Captured here because inside the badges Repeater `model` means the Repeater's own model.
              readonly property string jobWorkplace: model.workplace
              readonly property string jobLanguage: model.language
              readonly property string jobSource: model.source
              readonly property bool jobEasyApply: model.easyApply
              readonly property int jobApplicants: model.applicants
              readonly property int jobScore: model.score

              width: jobsList.width
              height: cardContent.implicitHeight + Style.space(20)
              radius: Style.cornerRadius
              color: jobMouse.containsMouse ? Qt.rgba(1, 1, 1, 0.08) : Qt.rgba(1, 1, 1, 0.04)
              border.color: model.status === "new" ? Color.accent : (model.easyApply ? Qt.rgba(0.96, 0.62, 0.05, 0.4) : Qt.rgba(1, 1, 1, 0.08))
              border.width: 1
              opacity: model.status === "applied" ? 0.6 : 1.0

              MouseArea {
                id: jobMouse
                anchors.fill: parent
                hoverEnabled: true
                acceptedButtons: Qt.LeftButton | Qt.RightButton | Qt.MiddleButton
                cursorShape: Qt.PointingHandCursor
                onClicked: function(mouse) {
                  if (mouse.button === Qt.RightButton) root.setStatus(model.jobId, model.status === "applied" ? "seen" : "applied")
                  else if (mouse.button === Qt.MiddleButton) root.setStatus(model.jobId, "dismissed")
                  else {
                    root.openJob(model.url, model.jobId, false)
                    if (model.status === "new") root.setStatus(model.jobId, "seen")
                  }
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
                Row {
                  spacing: Style.space(6)
                  Repeater {
                    model: [
                      root.tr(jobCard.jobWorkplace),
                      jobCard.jobLanguage === "pt" ? "🇧🇷" : jobCard.jobLanguage === "it" ? "🇮🇹" : jobCard.jobLanguage === "en" ? "🇬🇧" : "🌐",
                      jobCard.jobSource,
                      jobCard.jobEasyApply ? "⚡ Easy Apply" : "",
                      jobCard.jobApplicants >= 0 ? (jobCard.jobApplicants > 200 ? "200+" : jobCard.jobApplicants) + " " + root.tr("applicants") : "",
                      jobCard.jobScore > 0 ? jobCard.jobScore + "%" : ""
                    ].filter(function(s) { return s !== "" && s !== "—" })
                    Rectangle {
                      width: chip.implicitWidth + Style.space(10)
                      height: Style.space(16)
                      radius: Style.space(3)
                      color: Qt.rgba(1, 1, 1, 0.06)
                      Text { id: chip; anchors.centerIn: parent; text: modelData; font.pixelSize: Style.space(9); color: root.contentForeground }
                    }
                  }
                }
              }
            }

            Text {
              anchors.centerIn: parent
              visible: jobsList.count === 0 && !root.loadingJobs
              text: root.tr("empty")
              color: root.dimForeground
              font.family: root.contentFontFamily
              font.pixelSize: Style.font.body
            }
          }
        }
      }
    }
  }
}
