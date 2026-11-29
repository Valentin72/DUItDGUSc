using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Duit;
using Duit.Windows;

namespace UISeeker
{
    public partial class MainWindow
    {
        private WorkbenchWindow? _workbenchWindow;

        public MenuNavigator Navigator => _navigator;
        public InstrumentState State => _state;
        public SwitchableDeviceTransport Transport => _transport;
        public ConfigService ConfigService => _configService;
        public FrontPanelService FrontPanel => _frontPanel;

        public void AttachWorkbench(WorkbenchWindow wb) => _workbenchWindow = wb;

        public void ShowOrActivateWorkbench()
        {
            if (_workbenchWindow != null)
            {
                _workbenchWindow.Show();
                _workbenchWindow.Activate();
                return;
            }
            _workbenchWindow = new WorkbenchWindow(this);
            _workbenchWindow.Closed += (_, _) => _workbenchWindow = null;
            _workbenchWindow.Show();
        }

        public void CycleThemeFromWorkbench() { ThemeManager.Toggle(); ApplyDeviceTheme(ThemeManager.CurrentThemeName); }

        public void ApplyDeviceTheme(string name)
        {
            ThemeManager.ApplyToDevice(name, this);
            RefreshSoftKeyStates();
            RenderCurrentNode();
        }

        public void OpenThemeEditorFromWorkbench(Action<string>? onWbTheme = null, Action? onListChanged = null)
        {
            new Duit.Windows.ThemeEditorWindow(devTheme => ApplyDeviceTheme(devTheme), wbTheme => onWbTheme?.Invoke(wbTheme), onListChanged).Show();
        }

        public void ToggleInputModeFromWorkbench() => OnToggleInputModeClick(null, null);

        public void OpenFrontPanelStudioFromWorkbench() { }

        public void OpenCadMenuStudioFromWorkbench()
        {
            new Duit.Windows.AltiumMenuStudioWindow(_configService, _navigator, () => { RenderCurrentNode(); RefreshSoftKeyStates(); }).Show();
        }

        public void OpenCompositeStudioFromWorkbench() { }
        public void RefreshDisplayFromWorkbench()
        {
            RenderCurrentNode();
            RefreshSoftKeyStates();
        }
    }
}
