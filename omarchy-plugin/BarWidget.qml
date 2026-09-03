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
    if (!root.hasUrl) return "Jobnator — Not connected (click to configure URL)"
    if (root.jobCount === 0) return "Jobnator — Connected (0 jobs)"
    return "Jobnator — " + root.jobCount + " jobs"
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
      Rectangle {
        anchors.verticalCenter: parent.verticalCenter
        width: Style.space(16)
        height: Style.space(16)
        radius: Style.space(4)
        color: root.hasUrl ? (root.bar ? root.bar.barForeground : Color.foreground) : Qt.rgba(0.5, 0.5, 0.5, 0.35)

        Text {
          anchors.centerIn: parent
          text: "J"
          font.family: root.bar ? root.bar.fontFamily : Style.font.family
          font.pixelSize: Style.space(11)
          font.bold: true
          color: root.hasUrl ? (root.bar ? root.bar.barBackground : Color.background) : Color.foreground
        }
      }

      // Count badge if connected and has jobs
      Text {
        anchors.verticalCenter: parent.verticalCenter
        visible: root.hasUrl && root.jobCount > 0
        text: String(root.jobCount)
        color: root.bar ? root.bar.barForeground : Color.foreground
        font.family: root.bar ? root.bar.fontFamily : Style.font.family
        font.pixelSize: Style.bar.iconFont
        renderType: Text.NativeRendering
      }
    }

    onPressed: function(b) {
      if (b === Qt.MiddleButton) root.refresh()
      else root.togglePanel()
    }
  }
}
