import QtQuick
import QtQuick.Controls
import Quickshell
import Quickshell.Io
import qs.Commons
import qs.Ui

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

  // ---- State
  readonly property string settingsPath: "/home/rocha/.config/jobnator/settings.json"
  property string apiUrl: ""
  readonly property bool hasUrl: apiUrl !== ""
  property bool setupMode: false
  property string urlDraft: ""
  property string statusError: ""
  property bool isTesting: false
  property bool isScraping: false
  property bool loadingJobs: false

  // Scraper config
  property string sKeywords: ""
  property string sLocation: ""
  property int sWorkplaceType: 2
  property int sInterval: 30
  property bool loadingSettings: false
  property bool savingSettings: false
  property bool pluginAutoOpenChrome: false

  property var seenJobIds: []
  property var appliedJobIds: []

  // ---- Raw jobs storage (JS array, just for counting/filtering)
  property var allJobsRaw: []
  property string activeTab: "LOCAL" // "LOCAL", "ENGLISH", "UNDEFINED", "ALL", "SETTINGS"

  readonly property int jobCount: allJobsRaw.length
  readonly property int countLocal: {
    var c = 0; for (var i = 0; i < allJobsRaw.length; i++) { if (!allJobsRaw[i].isEnglish && !allJobsRaw[i].isUndefined) c++ } return c
  }
  readonly property int countEnglish: {
    var c = 0; for (var i = 0; i < allJobsRaw.length; i++) { if (allJobsRaw[i].isEnglish) c++ } return c
  }
  readonly property int countUndefined: {
    var c = 0; for (var i = 0; i < allJobsRaw.length; i++) { if (allJobsRaw[i].isUndefined) c++ } return c
  }

  // ---- Native ListModel for ListView (always reactive)
  ListModel { id: displayedModel }

  function rebuildDisplayed() {
    displayedModel.clear()
    if (activeTab === "SETTINGS") return
    for (var i = 0; i < allJobsRaw.length; i++) {
      var j = allJobsRaw[i]
      if (activeTab === "ALL") { displayedModel.append(j); continue }
      if (activeTab === "LOCAL" && !j.isEnglish && !j.isUndefined) displayedModel.append(j)
      else if (activeTab === "ENGLISH" && j.isEnglish) displayedModel.append(j)
      else if (activeTab === "UNDEFINED" && j.isUndefined) displayedModel.append(j)
    }
  }

  onAllJobsRawChanged: rebuildDisplayed()
  onActiveTabChanged: rebuildDisplayed()

  function open() {
    root.controller.show()
  }

  function close() {
    root.controller.hide()
  }

  function toggle() {
    if (root.opened) root.close()
    else root.open()
  }

  function switchPanel(direction) {
    if (root.bar && typeof root.bar.switchPanelFrom === "function")
      return root.bar.switchPanelFrom(root.barIdentity, direction)
    return false
  }

  function loadSettingsFromText(text) {
    var parsed = {}
    try { parsed = JSON.parse(text || "{}") } catch (e) { parsed = {} }
    
    if (parsed.pluginAutoOpenChrome !== undefined) {
      root.pluginAutoOpenChrome = parsed.pluginAutoOpenChrome
    }
    if (Array.isArray(parsed.appliedJobIds)) {
      root.appliedJobIds = parsed.appliedJobIds
    }

    if (typeof parsed.apiUrl === "string" && parsed.apiUrl.trim() !== "") {
      root.apiUrl = parsed.apiUrl.trim().replace(/\/$/, "")
      root.urlDraft = root.apiUrl
      root.setupMode = false
      refresh()
      fetchSettings()
    } else {
      root.apiUrl = ""
      root.setupMode = true
    }
  }

  function persistSettings() {
    settingsFile.setText(JSON.stringify({
      apiUrl: root.apiUrl,
      pluginAutoOpenChrome: root.pluginAutoOpenChrome,
      appliedJobIds: root.appliedJobIds
    }, null, 2) + "\n")
  }

  function toggleApplied(jobId) {
    var arr = root.appliedJobIds.slice()
    var idx = arr.indexOf(jobId)
    if (idx === -1) arr.push(jobId)
    else arr.splice(idx, 1)
    root.appliedJobIds = arr
    persistSettings()
  }

  function testAndConnect(targetUrl) {
    var candidate = (targetUrl || root.urlDraft || "").trim().replace(/\/$/, "")
    if (!candidate) {
      root.statusError = "Please enter a valid URL"
      return
    }
    root.isTesting = true
    root.statusError = ""
    pingProc.command = ["curl", "-s", "-f", "--max-time", "6", candidate + "/api/settings"]
    pingProc.testCandidateUrl = candidate
    pingProc.running = true
  }

  function refresh() {
    if (!root.hasUrl) return
    root.loadingJobs = true
    jobsProc.command = ["curl", "-s", "--max-time", "10", root.apiUrl + "/api/jobs"]
    jobsProc.running = true
  }

  function fetchSettings() {
    if (!root.hasUrl) return
    root.loadingSettings = true
    fetchSettingsProc.command = ["curl", "-s", "--max-time", "10", root.apiUrl + "/api/settings"]
    fetchSettingsProc.running = true
  }

  function saveScraperSettings() {
    if (!root.hasUrl) return
    root.savingSettings = true
    var payload = JSON.stringify({
      keywords: root.sKeywords,
      location: root.sLocation,
      workplaceType: root.sWorkplaceType,
      scrapeIntervalMinutes: root.sInterval
    })
    saveSettingsProc.command = [
      "curl", "-s", "-X", "POST",
      "-H", "Content-Type: application/json",
      "-d", payload,
      root.apiUrl + "/api/settings"
    ]
    saveSettingsProc.running = true
  }

  function triggerScrape() {
    if (!root.hasUrl || root.isScraping) return
    root.isScraping = true
    scrapeProc.command = ["curl", "-s", "-X", "POST", "--max-time", "10", root.apiUrl + "/api/scraper/run"]
    scrapeProc.running = true
  }

  function openJobLink(link) {
    if (!link) return
    openLinkProc.command = ["google-chrome-stable", link]
    openLinkProc.running = true
  }

  function clearJobs() {
    if (!root.hasUrl) return
    clearJobsProc.command = ["curl", "-s", "-X", "DELETE", "--max-time", "10", root.apiUrl + "/api/jobs"]
    clearJobsProc.running = true
  }

  function setPluginAutoOpen(val) {
    root.pluginAutoOpenChrome = val
    persistSettings()
  }

  // ---- Processes
  Process {
    id: pingProc
    property string testCandidateUrl: ""
    stdout: StdioCollector { id: pingOut; waitForEnd: true }
    stderr: StdioCollector { id: pingErr; waitForEnd: true }
    onExited: function(code) {
      root.isTesting = false
      if (code === 0) {
        var raw = String(pingOut.text || "").trim()
        try {
          var parsed = JSON.parse(raw)
          if (parsed) {
            root.apiUrl = pingProc.testCandidateUrl
            root.setupMode = false
            root.statusError = ""
            persistSettings()
            refresh()
            fetchSettings()
            return
          }
        } catch (e) {}
      }
      root.statusError = "Could not connect to backend (check URL or if backend is running)"
    }
  }

  Process {
    id: jobsProc
    stdout: StdioCollector {
      id: jobsOut
      waitForEnd: true
      onStreamFinished: {
        var raw = String(text || "").trim()
        if (raw === "") return
        try {
          var parsed = JSON.parse(raw)
          if (Array.isArray(parsed)) {
            // Standalone auto-open logic
            if (root.seenJobIds.length === 0) {
              // Initial load: populate seenJobIds without opening
              var initialIds = []
              for (var i = 0; i < parsed.length; i++) initialIds.push(parsed[i].id)
              root.seenJobIds = initialIds
            } else {
              // Subsequent load: check for new jobs
              var newSeenIds = root.seenJobIds.slice() // copy array
              for (var i = 0; i < parsed.length; i++) {
                var job = parsed[i]
                if (root.seenJobIds.indexOf(job.id) === -1) {
                  // This is a new job!
                  newSeenIds.push(job.id)
                  
                  // Auto-open if enabled and job is LOCAL
                  if (root.pluginAutoOpenChrome && !job.isEnglish && !job.isUndefined && job.link) {
                    var proc = Qt.createQmlObject('import Quickshell.Io; Process { command: ["google-chrome-stable", "' + job.link + '"] }', root)
                    proc.running = true
                  }
                }
              }
              root.seenJobIds = newSeenIds // update with new ids
            }
            
            root.allJobsRaw = parsed  // triggers onAllJobsRawChanged -> rebuildDisplayed()
          }
        } catch (e) {}
      }
    }
    onExited: function() {
      root.loadingJobs = false
    }
  }

  Process {
    id: fetchSettingsProc
    stdout: StdioCollector {
      id: fetchSettingsOut
      waitForEnd: true
      onStreamFinished: {
        var raw = String(text || "").trim()
        if (raw === "") return
        try {
          var parsed = JSON.parse(raw)
          if (parsed && typeof parsed.keywords === "string") {
            root.sKeywords = parsed.keywords
            root.sLocation = parsed.location
            root.sWorkplaceType = parsed.workplaceType
            root.sInterval = parsed.scrapeIntervalMinutes
          }
        } catch (e) {}
      }
    }
    onExited: function() {
      root.loadingSettings = false
    }
  }

  Process {
    id: saveSettingsProc
    onExited: function(code) {
      root.savingSettings = false
      if (code === 0) fetchSettings() // Refresh to confirm
    }
  }

  Process {
    id: scrapeProc
    onExited: function() {
      root.isScraping = false
      Qt.callLater(function() { refresh() })
    }
  }

  Process {
    id: openLinkProc
  }

  Process {
    id: clearJobsProc
    onExited: function() {
      Qt.callLater(function() { refresh() })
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

  Timer {
    interval: 120000 // 2 minutes
    repeat: true
    running: root.hasUrl && !root.opened // only when panel is closed (background)
    onTriggered: root.refresh()
  }

  Component {
    id: jobnatorIcon
    Text {
      text: "J"
      font.family: root.contentFontFamily
      font.pixelSize: Style.space(24)
      font.bold: true
      color: Color.accent
    }
  }

  KeyboardPanel {
    id: panel
    anchorItem: root.anchorItem
    owner: root.barIdentity
    bar: root.bar
    open: root.opened
    focusTarget: keyCatcher

    contentWidth: panel.fittedContentWidth(Style.space(480))
    contentHeight: panel.fittedContentHeight(panelColumn.implicitHeight, Style.space(680))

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
            ? (root.allJobsRaw.length + " jobs loaded · " + (root.apiUrl.length > 32 ? root.apiUrl.substring(0, 32) + "…" : root.apiUrl))
            : "Connect to your LinkedIn Scraper backend"
          foreground: root.contentForeground
          fontFamily: root.contentFontFamily
        }

        PanelSeparator {
          foreground: root.contentForeground
        }

        // ==========================================
        // VIEW 1: URL SETUP
        // ==========================================
        Column {
          width: parent.width
          visible: !root.hasUrl || root.setupMode
          spacing: Style.space(10)

          Text {
            width: parent.width
            text: "Backend API URL"
            font.family: root.contentFontFamily
            font.pixelSize: Style.font.headingSmall
            font.bold: true
            color: root.contentForeground
          }

          Text {
            width: parent.width
            text: "Enter your Jobnator backend address (e.g. Heroku or Local IP with port):"
            wrapMode: Text.WordWrap
            color: Qt.darker(root.contentForeground, 1.3)
            font.family: root.contentFontFamily
            font.pixelSize: Style.font.bodySmall
          }

          TextField {
            id: urlInput
            width: parent.width
            placeholderText: "https://jobnator-backend... or http://192.168.1.x:5056"
            text: root.urlDraft
            onTextChanged: root.urlDraft = text
            onAccepted: root.testAndConnect()
          }

          Text {
            visible: root.statusError !== ""
            width: parent.width
            text: root.statusError
            wrapMode: Text.WordWrap
            color: Color.urgent || "#f87171"
            font.family: root.contentFontFamily
            font.pixelSize: Style.font.bodySmall
            font.bold: true
          }

          Row {
            spacing: Style.space(8)

            Button {
              text: root.isTesting ? "Testing ping…" : "Connect & Save"
              bordered: true
              accent: Color.accent
              onClicked: root.testAndConnect()
            }

            Button {
              visible: root.hasUrl
              text: "Cancel"
              onClicked: {
                root.statusError = ""
                root.setupMode = false
              }
            }
          }
        }

        // ==========================================
        // VIEW 2: DASHBOARD
        // ==========================================
        Column {
          width: parent.width
          visible: root.hasUrl && !root.setupMode
          spacing: Style.space(10)

          Row {
            width: parent.width
            spacing: Style.space(6)

            Button {
              text: root.isScraping ? "Scraping…" : "🚀 Scrape Now"
              bordered: true
              accent: Color.accent
              onClicked: root.triggerScrape()
            }

            Button {
              text: root.loadingJobs ? "Refreshing…" : "↻ Refresh"
              onClicked: root.refresh()
            }

            Item { width: Style.space(8); height: 1 }

            Button {
              text: "🗑 Clear"
              onClicked: root.clearJobs()
            }

            Button {
              text: "⚙ URL"
              onClicked: {
                root.urlDraft = root.apiUrl
                root.statusError = ""
                root.setupMode = true
              }
            }
          }

          Row {
            width: parent.width
            spacing: Style.space(6)

            Button {
              text: "Local (" + root.countLocal + ")"
              selected: root.activeTab === "LOCAL"
              onClicked: root.activeTab = "LOCAL"
            }
            Button {
              text: "EN (" + root.countEnglish + ")"
              selected: root.activeTab === "ENGLISH"
              onClicked: root.activeTab = "ENGLISH"
            }
            Button {
              text: "Indefinido (" + root.countUndefined + ")"
              selected: root.activeTab === "UNDEFINED"
              onClicked: root.activeTab = "UNDEFINED"
            }
            Button {
              text: "All (" + root.jobCount + ")"
              selected: root.activeTab === "ALL"
              onClicked: root.activeTab = "ALL"
            }
            Item { width: Style.space(2); height: 1 }
            Button {
              text: "Settings"
              selected: root.activeTab === "SETTINGS"
              onClicked: root.activeTab = "SETTINGS"
            }
          }

          // ---- Scraper Settings View
          Column {
            width: parent.width
            visible: root.activeTab === "SETTINGS"
            spacing: Style.space(12)

            Text {
              text: "Scraper Configuration"
              font.family: root.contentFontFamily
              font.pixelSize: Style.font.headingSmall
              font.bold: true
              color: root.contentForeground
            }

            Column {
              width: parent.width
              spacing: Style.space(4)
              Text { text: "Keywords"; font.pixelSize: Style.font.bodySmall; color: Qt.darker(root.contentForeground, 1.2) }
              TextField {
                width: parent.width
                text: root.sKeywords
                onTextChanged: root.sKeywords = text
              }
            }

            Column {
              width: parent.width
              spacing: Style.space(4)
              Text { text: "Location"; font.pixelSize: Style.font.bodySmall; color: Qt.darker(root.contentForeground, 1.2) }
              TextField {
                width: parent.width
                text: root.sLocation
                onTextChanged: root.sLocation = text
              }
            }

            Column {
              width: parent.width
              spacing: Style.space(4)
              Text { text: "Workplace Type (1=On-site, 2=Remote, 3=Hybrid)"; font.pixelSize: Style.font.bodySmall; color: Qt.darker(root.contentForeground, 1.2) }
              TextField {
                width: parent.width
                text: String(root.sWorkplaceType)
                onTextChanged: {
                  var v = parseInt(text)
                  if (!isNaN(v)) root.sWorkplaceType = v
                }
              }
            }

            Column {
              width: parent.width
              spacing: Style.space(4)
              Text { text: "Interval (minutes)"; font.pixelSize: Style.font.bodySmall; color: Qt.darker(root.contentForeground, 1.2) }
              TextField {
                width: parent.width
                text: String(root.sInterval)
                onTextChanged: {
                  var v = parseInt(text)
                  if (!isNaN(v)) root.sInterval = v
                }
              }
            }

            Row {
              spacing: Style.space(8)
              Text { 
                anchors.verticalCenter: parent.verticalCenter
                text: "Auto-Open Chrome (Standalone):"
                font.pixelSize: Style.font.bodySmall
                color: root.contentForeground
              }
              Button {
                text: root.pluginAutoOpenChrome ? "ON" : "OFF"
                accent: root.pluginAutoOpenChrome ? Color.accent : "transparent"
                bordered: true
                onClicked: root.setPluginAutoOpen(!root.pluginAutoOpenChrome)
              }
            }

            Button {
              text: root.savingSettings ? "Saving..." : "Save Settings"
              bordered: true
              accent: Color.accent
              onClicked: root.saveScraperSettings()
            }
          }

          // ---- Jobs View
          ListView {
            id: jobsList
            visible: root.activeTab !== "SETTINGS"
            width: parent.width
            height: Style.space(420)
            clip: true
            spacing: Style.space(8)
            model: displayedModel
            ScrollBar.vertical: ScrollBar { policy: ScrollBar.AsNeeded }

            footer: Item { height: Style.space(8) }

            delegate: BorderSurface {
              property bool isApplied: root.appliedJobIds.indexOf(model.id) !== -1

              width: jobsList.width
              height: cardContent.implicitHeight + Style.space(20)
              radius: Style.cornerRadius
              color: isApplied ? Qt.rgba(1, 1, 1, 0.02) : (jobMouse.containsMouse ? Qt.rgba(1, 1, 1, 0.08) : Qt.rgba(1, 1, 1, 0.04))
              border.color: model.isEasyApply && !isApplied ? Qt.rgba(0.96, 0.62, 0.05, 0.4) : Qt.rgba(1, 1, 1, 0.08)
              border.width: 1
              opacity: isApplied ? 0.6 : 1.0

              MouseArea {
                id: jobMouse
                anchors.fill: parent
                hoverEnabled: true
                acceptedButtons: Qt.LeftButton | Qt.RightButton
                cursorShape: Qt.PointingHandCursor
                onClicked: function(mouse) {
                  if (mouse.button === Qt.RightButton) {
                    root.toggleApplied(model.id)
                  } else {
                    root.openJobLink(model.link)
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

                Row {
                  width: parent.width
                  spacing: Style.space(6)
                  Text {
                    width: parent.width - (model.isEasyApply ? Style.space(80) : 0)
                    text: model.title || "Untitled"
                    font.family: root.contentFontFamily
                    font.pixelSize: Style.font.headingSmall
                    font.bold: true
                    font.strikeout: isApplied
                    color: root.contentForeground
                    elide: Text.ElideRight
                  }
                  Rectangle {
                    visible: Boolean(model.isEasyApply)
                    width: Style.space(70)
                    height: Style.space(18)
                    radius: Style.space(4)
                    color: Qt.rgba(0.96, 0.62, 0.05, 0.2)
                    Text {
                      anchors.centerIn: parent
                      text: "⚡ Easy Apply"
                      font.pixelSize: Style.space(9)
                      font.bold: true
                      color: "#f59e0b"
                    }
                  }
                }

                Text {
                  width: parent.width
                  text: (model.company || "Unknown Company") + (model.location ? " • " + model.location : "")
                  font.family: root.contentFontFamily
                  font.pixelSize: Style.font.bodySmall
                  font.strikeout: isApplied
                  color: Qt.darker(root.contentForeground, 1.25)
                  elide: Text.ElideRight
                }

                Row {
                  spacing: Style.space(6)
                  Rectangle {
                    visible: Boolean(model.workplaceType)
                    width: wpText.implicitWidth + Style.space(10)
                    height: Style.space(16)
                    radius: Style.space(3)
                    color: Qt.rgba(1, 1, 1, 0.06)
                    Text {
                      id: wpText
                      anchors.centerIn: parent
                      text: model.workplaceType || ""
                      font.pixelSize: Style.space(9)
                      color: root.contentForeground
                    }
                  }
                  Rectangle {
                    visible: Boolean(model.timePosted)
                    width: tpText.implicitWidth + Style.space(10)
                    height: Style.space(16)
                    radius: Style.space(3)
                    color: Qt.rgba(1, 1, 1, 0.06)
                    Text {
                      id: tpText
                      anchors.centerIn: parent
                      text: model.timePosted || ""
                      font.pixelSize: Style.space(9)
                      color: Qt.darker(root.contentForeground, 1.3)
                    }
                  }
                }
              }
            }

            Text {
              anchors.centerIn: parent
              visible: jobsList.count === 0 && !root.loadingJobs
              text: "No jobs in this category."
              color: Qt.darker(root.contentForeground, 1.4)
              font.family: root.contentFontFamily
              font.pixelSize: Style.font.body
            }
          }
        }
      }
    }
  }
}
