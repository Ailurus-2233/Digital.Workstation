namespace DigitalWorkstation.Core.Abstractions.Contributions;

public enum FeatureRole { Tool, Settings, Notifications }
public enum ViewKind { Primary, Detail, Document }

public sealed record FeatureContribution(string Id, FeatureRole Role, string Title, int Order, string? IconPath,
    string Description, string Keywords, IToolViewBadge? Badge);

public sealed record ViewContribution(string Id, string FeatureId, ViewKind Kind, Type ViewType, string Title,
    bool IsDefaultDetail = false, Type? DocumentType = null);

/// <summary>将特性与动态工厂声明归一为同一组功能和视图。</summary>
public sealed record FeatureViews(IReadOnlyList<FeatureContribution> Features, IReadOnlyList<ViewContribution> Views)
{
    public static FeatureViews Create(IEnumerable<ToolViewContribution> tools, IEnumerable<IMainViewContribution> pages)
    {
        List<FeatureContribution> features = [];
        List<ViewContribution> views = [];
        foreach (var tool in tools)
        {
            features.Add(new(tool.Id, tool.Role, tool.Title, tool.Order, tool.IconPath, tool.Description, tool.Keywords, tool.Badge));
            views.Add(new(tool.Id, tool.Id, ViewKind.Primary, tool.ViewType, tool.Title));
        }
        foreach (var page in pages)
        {
            if (page.FeatureId == null)
                features.Add(new(page.Id, page.Role, page.Title, 0, null, "", "", null));
            var kind = page.DocumentType != null ? ViewKind.Document : page.FeatureId == null ? ViewKind.Primary : ViewKind.Detail;
            views.Add(new(page.Id, page.FeatureId ?? page.Id, kind, page.ViewType, page.Title, page.IsDefaultDetail, page.DocumentType));
        }
        return new(features, views);
    }

    public void Validate(bool isPlugin, IEnumerable<FeatureRole> existingRoles)
    {
        var roles = existingRoles.ToHashSet();
        foreach (var feature in Features)
        {
            if (!Enum.IsDefined(feature.Role) || (feature.Role != FeatureRole.Tool && (isPlugin || !roles.Add(feature.Role))))
                throw new InvalidDataException($"Invalid or duplicate role: {feature.Role}");
            if (Views.Count(v => v.FeatureId == feature.Id && v.Kind == ViewKind.Primary) != 1)
                throw new InvalidDataException($"Expected one primary view for {feature.Id}");
        }
        foreach (var view in Views)
        {
            if (string.IsNullOrWhiteSpace(view.Title) || view.ViewType.IsAbstract || view.ViewType.ContainsGenericParameters ||
                !typeof(Avalonia.Controls.Control).IsAssignableFrom(view.ViewType) ||
                !Features.Any(f => f.Id == view.FeatureId) || (view.IsDefaultDetail && view.Kind != ViewKind.Detail))
                throw new InvalidDataException($"Invalid view: {view.Id}");
        }
    }
}
