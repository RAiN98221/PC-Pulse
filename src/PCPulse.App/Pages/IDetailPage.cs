namespace PCPulse.Pages;

/// <summary>A page the dashboard opens from one of its cards.</summary>
public interface IDetailPage
{
    /// <summary>Raised when the page's back button is used.</summary>
    event EventHandler? BackRequested;

    /// <summary>Moves the keyboard to the back button.</summary>
    void FocusBack();
}
