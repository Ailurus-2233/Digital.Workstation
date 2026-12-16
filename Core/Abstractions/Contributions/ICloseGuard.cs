namespace DigitalWorkstation.Core.Abstractions.Contributions;

public enum CloseReason { Single, Batch, Replace, Exit }
public enum CloseDecision { Allow, Deny, Confirm }
public sealed record CloseCheck(CloseDecision Decision, string? Message = null);

public interface ICloseGuard
{
    Task<CloseCheck> CheckCloseAsync(CloseReason reason);
}
