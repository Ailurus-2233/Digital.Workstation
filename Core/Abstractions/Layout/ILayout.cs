using Prism.Ioc;
using Avalonia.Controls;

namespace DigitalWorkstation.Core.Abstractions.Layout;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LayoutAttribute(string id) : Attribute
{
    public string Id { get; } = id;
    public string? Name { get; init; }
    public int Order { get; init; }
}

public interface ILayout
{
    void RegisterServices(IContainerRegistry registry);
    Window CreateMainWindow(IContainerProvider provider);
}

public interface ILayoutBinder
{
    void Bind(Window window, IContainerProvider provider);
    void Unbind(Window window);
}
