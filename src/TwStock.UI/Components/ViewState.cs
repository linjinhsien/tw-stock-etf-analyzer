namespace TwStock.UI.Components;

/// <summary>The states every data-driven component can be in (REQ-CMP-2, REQ-NFR-5).</summary>
public enum ViewState
{
    Ready,
    Loading,
    Empty,
    Error,
}

/// <summary>Direction of a price change. Up is red and down is green (REQ-TA-4).</summary>
public enum ChangeDirection
{
    Up,
    Down,
    Flat,
}

public static class ChangeDirections
{
    /// <summary>Uses the absolute change when present, otherwise the percent; no value counts as unchanged.</summary>
    public static ChangeDirection Of(decimal? change, decimal? percent = null)
    {
        var value = change ?? percent;
        return value switch
        {
            > 0m => ChangeDirection.Up,
            < 0m => ChangeDirection.Down,
            _ => ChangeDirection.Flat,
        };
    }

    public static string Css(ChangeDirection direction) => direction switch
    {
        ChangeDirection.Up => "up",
        ChangeDirection.Down => "down",
        _ => "flat",
    };
}