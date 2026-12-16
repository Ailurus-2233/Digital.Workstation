using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.MailReader.Inbox;
using DigitalWorkstation.MailReader.Reading;
using DigitalWorkstation.Core.Common.Events;

namespace DigitalWorkstation.MailReader.Prototype;

internal static class ReadingPreview
{
    private static bool ShowReplySample => Environment.GetCommandLineArgs().Contains("--mail-reply-prototype");
    internal static bool ShowSampleAtStartup => ShowReplySample || Environment.GetCommandLineArgs().Contains("--mail-reading-prototype");

    // The sample travels through the regular document route, without entering the inbox or cache.
    internal static void OpenWhenReady(IEventAggregator events, IViewNavigationService navigation)
    {
        var progress = events.GetEvent<StartupProgressEvent>();
        SubscriptionToken? subscription = null;
        subscription = progress.Subscribe(state =>
        {
            if (state.Phase != StartupPhase.Ready) return;
            subscription?.Dispose();
            var mail = ShowReplySample ? ReplySample() : Sample;
            _ = navigation.OpenDocumentAsync(new DocumentRequest(MailMainView.ViewId, mail.Id, mail.Subject, mail));
        }, keepSubscriberReferenceAlive: true);
    }

    internal static MailMessage Sample { get; } = new("prototype:reading-layout", "周五走查安排与会前准备",
        "林澄 <lin.cheng@example.com>", "产品组 <product@example.com>，设计组 <design@example.com>",
        new DateTimeOffset(2026, 12, 8, 9, 40, 0, TimeSpan.FromHours(8)), "")
    {
        Content = new([
            new("p", [new("大家好，")]),
            new("p", [new("这周五我们一起走查新版收件箱。请提前选一封日常工作中需要核对附件的邮件，会议议程和走查清单随信附上。")]),
            new("heading", [new("会议安排")], HeadingLevel: 3),
            new("p", [new("12 月 11 日（周五）14:00–14:30", Bold: true), new("，三楼讨论室。前十分钟自由阅读，随后一起核对收件人和附件。")]),
            new("heading", [new("会前准备")], HeadingLevel: 3),
            new("p", [new("请把阅读时需要来回查找的信息记在附件清单里。周四下班前回复这封邮件，我会把大家的观察汇总到议程中。")]),
            new("p", [new("周五见！\n林澄")])
        ], [], [new("会议议程.png", "image/png", AgendaImage()), new("走查清单.txt", "text/plain", System.Text.Encoding.UTF8.GetBytes("邮件主题：\n收件人：\n需要核对的信息：\n"))])
    };

    internal static MailMessage ReplySample()
    {
        using var mime = new MimeKit.MimeMessage();
        mime.From.Add(new MimeKit.MailboxAddress("林澄", "lin@example.com"));
        mime.To.Add(new MimeKit.MailboxAddress("周宁", "zhou@example.com"));
        mime.Cc.Add(new MimeKit.MailboxAddress("陈露", "chen@example.com"));
        mime.Cc.Add(new MimeKit.MailboxAddress("设计组", "design@example.com"));
        mime.Date = new DateTimeOffset(2026, 12, 8, 14, 20, 0, TimeSpan.FromHours(8));
        mime.Subject = "回复：周五走查的时间确认";
        var body = new MimeKit.BodyBuilder { HtmlBody = """
            <p>周宁，会议室已经订好。我们周五 <strong>14:00</strong> 在三楼见。</p>
            <p>我把设计组抄送进来了，方便大家同步。议程按你建议的顺序进行。</p>
            <div>Original:</div>
            <ul>
              <li>From: 周宁 &lt;zhou@example.com&gt;</li>
              <li>Date: 2026-12-08 11:30:00(中国 (GMT+08:00))</li>
              <li>To: 林澄 &lt;lin@example.com&gt;</li>
              <li>Cc: 评审组 &lt;review@example.com&gt;, 陈露 &lt;chen@example.com&gt;</li>
              <li>Subject: 周五走查的时间确认</li>
            </ul>
            <p>周五下午可以。能否先看阅读体验，再用最后十分钟核对附件？</p>
            <blockquote>
              <div>---- 转发的原邮件 ----</div>
              <table>
                <tr><td>发件人</td><td>陈露 &lt;chen@example.com&gt;</td></tr>
                <tr><td>日期</td><td>2026年12月8日 09:10</td></tr>
                <tr><td>收件人</td><td>产品组 &lt;product@example.com&gt;</td></tr>
                <tr><td>抄送人</td><td>设计组 &lt;design@example.com&gt;</td></tr>
                <tr><td>主题</td><td>周五走查安排</td></tr>
              </table>
              <p>建议安排半小时，想请产品和设计一起确认走查时间。</p>
            </blockquote>
            """ };
        body.Attachments.Add("会议议程.png", AgendaImage());
        mime.Body = body.ToMessageBody();
        return MailContentReader.Read("prototype:reply-layout", mime);
    }
    private static byte[] AgendaImage()
    {
        using var stream = typeof(ReadingPreview).Assembly.GetManifestResourceStream("reading-preview-agenda.png")!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
