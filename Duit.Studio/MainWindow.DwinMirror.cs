using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using UISeeker.Services;

namespace UISeeker
{
    public partial class MainWindow
    {
        public static readonly DwinSerialMirrorService DwinMirror = new();
        private string? _lastMirroredNodeId;
        private bool _dwinTagHooked;

        private void InitDwinMirrorControls()
        {
            if (!_dwinTagHooked && _state != null)
            {
                _dwinTagHooked = true;
                _state.TagChanged += (tag, val) => DwinMirror.SyncTag(tag, val);
            }
            if (CbDwinPort == null) return;
            var ports = DwinSerialMirrorService.GetAvailablePorts();
            CbDwinPort.ItemsSource = ports;
            int idx = Array.IndexOf(ports, "COM15");
            CbDwinPort.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private void OnToggleDwinMirrorClick(object? sender, RoutedEventArgs e)
        {
            if (DwinMirror.IsConnected)
            {
                DwinMirror.Disconnect();
                if (BtnDwinMirror != null) { BtnDwinMirror.Content = "📺 ЗЕРКАЛО: ВЫКЛ"; BtnDwinMirror.ClearValue(Button.BackgroundProperty); }
                return;
            }
            string port = CbDwinPort?.SelectedItem?.ToString() ?? "COM15";
            if (DwinMirror.Connect(port, 115200))
            {
                _lastMirroredNodeId = null;
                if (BtnDwinMirror != null) { BtnDwinMirror.Content = $"📺 DWIN: {port}"; BtnDwinMirror.Background = SolidColorBrush.Parse("#15803D"); }
                SyncCurrentScreenToDwin();
            }
            else if (BtnDwinMirror != null) BtnDwinMirror.Content = $"⚠ Ошибка {port}";
        }

        public void SyncCurrentScreenToDwin()
        {
            if (!DwinMirror.IsConnected || _navigator?.CurrentNode == null) return;
            string curId = _navigator.CurrentNode.Id;
            if (curId != _lastMirroredNodeId)
            {
                _lastMirroredNodeId = curId;
                int pageIdx = _navigator.Config.Nodes.Select(n => n.Id).ToList().IndexOf(curId);
                if (pageIdx >= 0) DwinMirror.SwitchPage(pageIdx);
            }
            if (_state != null) DwinMirror.SyncAllFromState(_state);
        }
    }
}