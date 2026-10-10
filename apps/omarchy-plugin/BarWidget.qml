import QtQuick
import Quickshell.Io
import qs.Commons
import qs.Ui

BarWidget {
  id: root
  moduleName: "rocha.jobnator"

  function injectPanel() {
    var target = panelLoader.item
    if (!target) return
    if ("bar" in target) target.bar = root.bar
    if ("settings" in target) target.settings = root.settings
    if ("anchorItem" in target) target.anchorItem = button
    if ("hostWidget" in target) target.hostWidget = root
  }

  function refresh() {
    if (panelLoader.item && panelLoader.item.refresh) panelLoader.item.refresh()
  }

  readonly property bool opened: panelLoader.item ? panelLoader.item.opened === true : false

  function open() {
    if (panelLoader.item) panelLoader.item.open()
  }

  function close() {
    if (panelLoader.item) panelLoader.item.close()
  }

  function togglePanel() {
    if (panelLoader.item) panelLoader.item.toggle()
  }

  readonly property bool popoutSwitchClosing: panelLoader.item ? panelLoader.item.popoutSwitchClosing === true : false

  function closeForPopoutSwitch() {
    if (panelLoader.item) panelLoader.item.closeForPopoutSwitch()
  }

  readonly property bool hasUrl: panelLoader.item ? panelLoader.item.hasUrl : false
  readonly property int jobCount: panelLoader.item ? panelLoader.item.jobCount : 0

  readonly property string tooltipText: {
    if (!root.hasUrl) return "Jobnator — " + (panelLoader.item ? panelLoader.item.tr("notConnected") : "")
    return "Jobnator — " + root.jobCount + " " + (panelLoader.item ? panelLoader.item.tr("newJobs") : "")
  }

  function injectPanelAndRefresh() {
    injectPanel()
    if (panelLoader.item && panelLoader.item.refresh) panelLoader.item.refresh()
  }

  implicitWidth: button.implicitWidth
  implicitHeight: button.implicitHeight

  onBarChanged: injectPanel()
  onSettingsChanged: injectPanel()

  Loader {
    id: panelLoader
    active: true
    source: Qt.resolvedUrl("Panel.qml")
    visible: false
    onLoaded: {
      root.injectPanel()
      Qt.callLater(root.injectPanelAndRefresh)
    }
  }

  IpcHandler {
    target: "rocha.jobnator"

    function refresh() { root.refresh() }
    function open() { root.open() }
    function close() { root.close() }
    function show() { root.open() }
    function hide() { root.close() }
    function toggle() { root.togglePanel() }
    // Opens the panel on a view (jobs | filters | searches | activity | settings)
    // or on a jobs status list (new | seen | saved | applied | dismissed | hidden).
    function tab(name: string) {
      var panel = panelLoader.item
      if (!panel) return
      if (["new", "seen", "saved", "applied", "dismissed", "hidden"].indexOf(name) !== -1) {
        panel.statusTab = name
        panel.activeTab = "jobs"
      } else {
        panel.activeTab = name
      }
      root.open()
    }
    // Opens the panel on one job's details.
    function job(id: int) {
      if (!panelLoader.item) return
      root.open()
      panelLoader.item.openDetail(id)
    }
  }

  WidgetButton {
    id: button
    anchors.fill: parent
    bar: root.bar
    tooltipText: root.tooltipText
    labelVisible: false
    hasVisualContent: true
    fixedWidth: root.vertical ? -1 : Math.ceil(contentRow.implicitWidth + Style.spaceReal(horizontalMargin) * 2)
    fixedHeight: root.vertical ? Math.ceil(contentRow.implicitHeight + Style.spaceReal(verticalPadding) * 2) : -1

    Row {
      id: contentRow
      anchors.centerIn: parent
      spacing: Style.space(4)

      // Stylized uppercase "J" icon
      Text {
        anchors.verticalCenter: parent.verticalCenter
        text: "J"
        font.family: root.bar ? root.bar.fontFamily : Style.font.family
        font.pixelSize: Style.space(16)
        font.bold: true
        color: root.hasUrl ? (root.bar ? root.bar.barForeground : Color.foreground) : Qt.rgba(0.5, 0.5, 0.5, 0.35)
      }
    }

    onPressed: function(b) {
      if (b === Qt.MiddleButton) root.refresh()
      else root.togglePanel()
    }
  }
}
