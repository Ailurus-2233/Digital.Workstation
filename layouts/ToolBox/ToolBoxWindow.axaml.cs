using Avalonia.Input;
using Ursa.Controls;

namespace DigitalWorkstation.ToolBox;

public partial class ToolBoxWindow : UrsaWindow
{
    protected override Type StyleKeyOverride => typeof(UrsaWindow);

    public ToolBoxWindow()
    {
        InitializeComponent();
        KeyBindings.Add(new KeyBinding
        {
            Gesture = new KeyGesture(Key.K, KeyModifiers.Control),
            Command = new DelegateCommand(Library.FindTool)
        });
    }
}
