using DigitalWorkstation.MailReader.Prototype;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using System.ComponentModel;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader;

// Renders only the parsed data model. HTML, CSS, image paths and XAML are never executed.
public sealed class MailContentView : StackPanel
{
    public static readonly StyledProperty<MailMessage?> MessageProperty =
        AvaloniaProperty.Register<MailContentView, MailMessage?>(nameof(Message));
    private readonly List<Bitmap> _bitmaps = [];
    private MailService? _source;
    private MailMessage? _shown;
    private bool _online;
    private CancellationTokenSource? _preview;
    public MailMessage? Message { get => GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
    public MailContentView() { Spacing = 10; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MessageProperty) Render();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_source != null) _source.PropertyChanged -= SourceChanged;
        _source = null;
        base.OnDetachedFromVisualTree(e); Clear();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _source = this.FindAncestorOfType<MailReadingView>()?.AttachmentSource;
        if (_source != null) _source.PropertyChanged += SourceChanged;
        Render();
    }
    private void SourceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MailService.MailboxOnline) or nameof(MailService.Messages))) return;
        var current = CurrentMessage();
        if (!ReferenceEquals(current,_shown) || _online != (current != null && _source?.CanFetchAttachments(current) == true))
            Render();
    }
    private MailMessage? CurrentMessage() => Message is not {} m ? null : _source?.Messages.FirstOrDefault(n=>n.Id==m.Id) ?? m;
    private void Clear()
    {
        _preview?.Cancel();
        _preview = null;
        Children.Clear();
        foreach (var bitmap in _bitmaps) bitmap.Dispose();
        _bitmaps.Clear();
    }
    private static SelectableTextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
    private void Render()
    {
        Clear();
        var message = _shown = CurrentMessage();
        _online = message != null && _source?.CanFetchAttachments(message) == true;
        if (message is null) return;
        var content = message.Content ?? new MailContent([new MailBlock("paragraph", [new MailRun(message.Body)])], [], []);
        var displayedImages = new HashSet<string>(StringComparer.Ordinal);
        var sections = ReplySections.Split(message, content.Blocks);
        if (sections is { Count: > 0 })
        {
            var prototype = new ReplyReadingPrototype();
            prototype.SetSections(sections, (target, blocks) => RenderBlocks(target, blocks, content, displayedImages));
            Children.Add(prototype);
        }
        else if (PipelineMailLayout.Read(message,content.Blocks) is {} rows)
            RenderPipeline(rows,content,displayedImages);
        else RenderBlocks(this, content.Blocks, content, displayedImages);
        if (content.Attachments.Length == 0) return;
        var grouped = content.Attachments.ToLookup(MailAttachmentImages.IsImage);
        var images = grouped[true].ToArray();
        bool previewUnavailable = false;
        foreach (var image in images)
        {
            if (image.Data is null || (image.ContentId is not null && displayedImages.Contains(image.ContentId))) continue;
            if (!TryAddImage(this, MailAttachmentImages.ImageType(image), image.Data, image.Name, 360))
                previewUnavailable = true;
        }
        if (previewUnavailable) Children.Add(Text(MailResources.ImagePreviewUnavailable));
        var missing = images.Where(i=>i.Data == null && i.Section != null &&
            (i.ContentId == null || !displayedImages.Contains(i.ContentId)) && MailImageDecoder.Supports(MailAttachmentImages.ImageType(i))).ToArray();
        if (_online && missing.Length != 0)
        {
            var panel = new StackPanel { Spacing=8 };
            Children.Add(panel);
            _preview = new CancellationTokenSource();
            _ = PreviewAsync(_source!,message,missing,panel,_preview);
        }
        Children.Add(new MailAttachmentsView(images, grouped[false],message,_source));
    }
    private async Task PreviewAsync(MailService source, MailMessage message, MailAttachment[] images, StackPanel panel,
        CancellationTokenSource request)
    {
        try
        {
            var loaded = await source.FetchAttachmentsAsync(message,images,request.Token);
            foreach (var image in loaded)
                if (!TryAddImage(panel,MailAttachmentImages.ImageType(image),image.Data!,image.Name,360))
                    panel.Children.Add(Text(MailResources.ImagePreviewUnavailable));
        }
        catch (OperationCanceledException) { }
        catch { if (!request.IsCancellationRequested) panel.Children.Add(Text(MailResources.ImagePreviewUnavailable)); }
        finally { if (_preview == request) _preview=null; request.Dispose(); }
    }
    private void RenderBlocks(StackPanel target, IEnumerable<MailBlock> blocks, MailContent content, HashSet<string> displayedImages)
    {
        var table = new List<MailBlock>();
        void FlushTable()
        {
            if (table.Count == 0) return;
            target.Children.Add(RenderTable(table,content,displayedImages));
            table.Clear();
        }
        foreach (var block in blocks)
        {
            if (block.Cell is {IsValid:true} cell)
            {
                if (table.Count != 0 && table[^1].Cell!.Table != cell.Table) FlushTable();
                table.Add(block);
                continue;
            }
            FlushTable();
            if (block.Kind == "unsupported-image")
            {
                target.Children.Add(Text($"[{MailResources.InlineImageUnavailable}] {block.Description}"));
                continue;
            }
            if (block.Kind == "image")
            {
                if (RenderImage(target, block, content)) displayedImages.Add(block.ImageId!);
                continue;
            }
            target.Children.Add(BlockText(block));
        }
        FlushTable();
    }

    private Control RenderTable(List<MailBlock> blocks, MailContent content, HashSet<string> displayedImages)
    {
        var groups = blocks.GroupBy(b => b.Cell!).ToArray();
        int columns = groups.Max(g => g.Key.Column + g.Key.ColumnSpan);
        int rows = groups.Max(g => g.Key.Row + g.Key.RowSpan);
        var weights = Enumerable.Repeat(4d,columns).ToArray();
        var grid = new Grid();
        foreach (var group in groups)
        {
            var cell = group.Key;
            if (cell.ColumnSpan == 1)
            {
                var longest = group.Max(b => b.Runs.Sum(r => (long)r.Text.Length));
                weights[cell.Column] = Math.Max(weights[cell.Column], Math.Clamp(Math.Sqrt(longest)*3,4,28));
            }
            var panel = new StackPanel { Spacing=4 };
            RenderBlocks(panel,group.Select(b => b with { Cell=null }),content,displayedImages);
            var frame = new Border { Padding=new Thickness(7,5), Child=panel,
                BorderThickness=new Thickness(cell.Column==0 ? 1:0,cell.Row==0 ? 1:0,1,1) };
            frame.Bind(Border.BorderBrushProperty,this.GetResourceObservable("SemiColorBorder"));
            if (cell.Header || cell.Row==0 && cell.ColumnSpan==columns)
                frame.Bind(Border.BackgroundProperty,this.GetResourceObservable("SemiColorFill1"));
            Grid.SetRow(frame,cell.Row);
            Grid.SetColumn(frame,cell.Column);
            Grid.SetRowSpan(frame,cell.RowSpan);
            Grid.SetColumnSpan(frame,cell.ColumnSpan);
            grid.Children.Add(frame);
        }
        foreach (var weight in weights) grid.ColumnDefinitions.Add(new ColumnDefinition(weight,GridUnitType.Star) { MinWidth=48 });
        for (int i=0;i<rows;i++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        // Keep narrow columns readable, and scroll only the table when the pane is too small.
        double minimumWidth = weights.Sum(w => Math.Max(48,w*6));
        grid.Width=minimumWidth;
        var scroll = new ScrollViewer { Content=grid, HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        scroll.SizeChanged += (_,e) => grid.Width=Math.Max(minimumWidth,e.NewSize.Width);
        return scroll;
    }

    private SelectableTextBlock BlockText(MailBlock block)
    {
        bool hasLinks = block.Runs.Any(r => MailHtmlReader.TryWebLink(r.Link,out _));
        SelectableTextBlock text = hasLinks ? new MailLinkText(OpenLink)
            { TextWrapping=TextWrapping.Wrap, Focusable=true } : Text("");
        text.Margin = new Thickness(Math.Min(block.Level, 12) * 16, 0, 0, 0);
        text.FontSize = block.Kind == "heading" ? Math.Clamp(26 - block.HeadingLevel * 2, 16, 24) : 14;
        text.FontWeight = block.Kind == "heading" ? FontWeight.SemiBold : FontWeight.Normal;
        if (block.Kind == "quote") text.FontStyle = FontStyle.Italic;
        foreach (var run in block.Runs)
        {
            var inline = new Run(run.Text)
            {
                FontWeight = run.Bold ? FontWeight.Bold : text.FontWeight,
                FontStyle = run.Italic ? FontStyle.Italic : text.FontStyle
            };
            if (text is MailLinkText links) links.AddRun(inline,run.Link);
            else text.Inlines!.Add(inline);
        }
        return text;
    }

    private async void OpenLink(Uri address)
    {
        try
        {
            if (TopLevel.GetTopLevel(this) is {} top && await top.Launcher.LaunchUriAsync(address)) return;
        }
        catch { }
        _source?.ReportLinkFailure();
    }

    private void RenderPipeline(List<PipelineMailLayout.Row> rows, MailContent content, HashSet<string> displayedImages)
    {
        var panel = new StackPanel { Spacing=9 };
        Children.Add(panel);
        foreach (var row in rows)
        {
            if (row.Label.Length > 0)
            {
                var grid = new Grid { ColumnDefinitions=new ColumnDefinitions("2*,5*"), ColumnSpacing=12, Margin=new Thickness(12,2) };
                var label=BlockText(new MailBlock("paragraph",row.Label));
                label.Bind(SelectableTextBlock.ForegroundProperty,this.GetResourceObservable("SemiColorText2"));
                var value=BlockText(row.Value);
                Grid.SetColumn(value,1);
                grid.Children.Add(label);
                grid.Children.Add(value);
                panel.Children.Add(grid);
            }
            else if (panel.Children.Count == 0 && row.Value.Kind == "paragraph")
            {
                var heading=BlockText(row.Value with { Kind="heading", HeadingLevel=4 });
                var banner=new Border { Padding=new Thickness(12,8), BorderThickness=new Thickness(3,0,0,0), Child=heading };
                banner.Bind(Border.BorderBrushProperty,this.GetResourceObservable("ToolBoxAccent"));
                banner.Bind(Border.BackgroundProperty,this.GetResourceObservable("SemiColorFill0"));
                panel.Children.Add(banner);
            }
            else RenderBlocks(panel,[row.Value],content,displayedImages);
        }
    }
    private bool RenderImage(StackPanel target, MailBlock block, MailContent content)
    {
        var matches = content.Images.Where(i => i.Id == block.ImageId).ToArray();
        if (block.ImageId is not null && matches.Length == 1)
        {
            var image = matches[0];
            if (TryAddImage(target, image.MediaType, image.Data, block.Description, 600))
            {
                if (!string.IsNullOrWhiteSpace(block.Description)) target.Children.Add(Text(block.Description));
                return true;
            }
        }
        target.Children.Add(Text($"[{(block.ImageId is null ? MailResources.RemoteImageBlocked : MailResources.InlineImageUnavailable)}] {block.Description}"));
        return false;
    }

    private bool TryAddImage(StackPanel target, string mediaType, byte[] data, string? description, double maxHeight)
    {
        if (!MailImageDecoder.Supports(mediaType)) return false;
        Bitmap bitmap;
        try { bitmap = MailImageDecoder.Decode(data); }
        catch { return false; }
        _bitmaps.Add(bitmap);
        var image = new Image { Source = bitmap, MaxWidth = 900, MaxHeight = maxHeight, Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        if (!string.IsNullOrWhiteSpace(description)) Avalonia.Automation.AutomationProperties.SetName(image, description);
        target.Children.Add(image);
        return true;
    }
}
