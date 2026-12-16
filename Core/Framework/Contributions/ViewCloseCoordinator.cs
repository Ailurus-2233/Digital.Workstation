using Avalonia.Controls;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Framework.Windows;

namespace DigitalWorkstation.Core.Framework.Contributions;

public sealed record CloseTarget(Control Page, string Title);

/// <summary>所有目标通过预检后才提交移除。等待期间若编辑对象或草稿发生变化，重新检查。</summary>
public sealed class ViewCloseCoordinator
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<bool> ExecuteAsync(IReadOnlyList<CloseTarget> targets, CloseReason reason,
        Func<string, string, Task<TabCloseChoice>> confirm, Func<bool> valid, Func<Task> commit)
    {
        await gate.WaitAsync();
        try
        {
            if (!valid()) return false;
            var approvals = new Dictionary<Control, (IEditableView? Editor, long Version, ICloseGuard? Guard)>();
            while (valid())
            {
                var complete = true;
                foreach (var target in targets)
                {
                    var page = target.Page;
                    var editor = TabEditing.GetEditor(page);
                    var guard = page.DataContext as ICloseGuard ?? page as ICloseGuard;
                    var version = editor?.DraftVersion ?? 0;
                    if (editor?.PendingSave is { IsCompleted: false } pending)
                    {
                        await pending;
                        complete = false;
                        break;
                    }
                    if (approvals.TryGetValue(page, out var prior) && ReferenceEquals(prior.Editor, editor)
                        && ReferenceEquals(prior.Guard, guard) && prior.Version == version) continue;

                    bool Unchanged() => valid() && ReferenceEquals(editor, TabEditing.GetEditor(page))
                        && ReferenceEquals(guard, page.DataContext as ICloseGuard ?? page as ICloseGuard)
                        && (editor?.DraftVersion ?? 0) == version && editor?.PendingSave is not { IsCompleted: false };
                    complete = false;
                    var check = guard == null ? new CloseCheck(CloseDecision.Allow) : await guard.CheckCloseAsync(reason);
                    if (!Unchanged()) break;
                    if (check.Decision == CloseDecision.Deny) return false;
                    if (editor?.HasUnsavedChanges == true || check.Decision == CloseDecision.Confirm)
                    {
                        var choice = await confirm(target.Title, check.Message ?? editor?.ClosePrompt ?? target.Title);
                        if (choice == TabCloseChoice.Cancel) return false;
                        if (!Unchanged()) break;
                        if (choice == TabCloseChoice.Save && editor?.HasUnsavedChanges == true)
                        {
                            if (!await editor.SaveChangesAsync() || editor.HasUnsavedChanges) return false;
                            if (!Unchanged()) break;
                        }
                    }
                    approvals[page] = (editor, version, guard);
                    break;
                }
                if (!complete) continue;
                await commit();
                return true;
            }
            return false;
        }
        catch (Exception error)
        {
            Logger.Error(error, "View close failed", nameof(ViewCloseCoordinator));
            return false;
        }
        finally { gate.Release(); }
    }
}
