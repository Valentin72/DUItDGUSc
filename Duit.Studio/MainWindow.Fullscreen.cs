using Avalonia.Controls;
using Avalonia.Input;
using Duit;
using WinDecor = Avalonia.Controls.WindowDecorations;

namespace UISeeker
{
    public partial class MainWindow
    {
        public void ToggleFullscreenMode()
        {
            if (WindowState == WindowState.FullScreen)
            {
                WindowDecorations = WinDecor.Full;
                WindowState = WindowState.Normal;
                Width = 1024;
                Height = 600;
            }
            else
            {
                WindowDecorations = WinDecor.None;
                WindowState = WindowState.FullScreen;
            }
        }

        public void ProcessKey(Key key)
        {
            if (key == Key.F11) { ToggleFullscreenMode(); return; }
            if (key == Key.F12) { ShowOrActivateWorkbench(); return; }

            SoftKeyId? id = key switch
            {
                Key.F1 => SoftKeyId.L1,
                Key.F2 => SoftKeyId.L2,
                Key.F3 => SoftKeyId.L3,
                Key.F4 => SoftKeyId.L4,
                Key.F5 => SoftKeyId.L5,
                Key.F6 => SoftKeyId.R1,
                Key.F7 => SoftKeyId.R2,
                Key.F8 => SoftKeyId.R3,
                Key.F9 => SoftKeyId.R4,
                Key.F10 => SoftKeyId.R5,
                Key.D1 or Key.NumPad1 => SoftKeyId.Tab1,
                Key.D2 or Key.NumPad2 => SoftKeyId.Tab2,
                Key.D3 or Key.NumPad3 => SoftKeyId.Tab3,
                Key.D4 or Key.NumPad4 => SoftKeyId.Tab4,
                Key.D5 or Key.NumPad5 => SoftKeyId.Tab5,
                _ => null
            };
            if (id.HasValue) HandleSoftKey(id.Value);
        }
    }
}
