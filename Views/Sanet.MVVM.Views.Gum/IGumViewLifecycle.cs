namespace Sanet.MVVM.Views.Gum;

/// <summary>
/// Exposes explicit lifecycle hooks for Gum-hosted views.
/// </summary>
/// <remarks>
/// Gum Forms has no reliable visual-tree attached and detached events. Hosts and navigation
/// services should call <see cref="Attach"/> when a view is shown and <see cref="Detach"/> when
/// it is hidden.
/// </remarks>
public interface IGumViewLifecycle
{
    /// <summary>
    /// Attaches the current view model's handlers. Repeated calls are ignored while the view is
    /// already attached.
    /// </summary>
    void Attach();

    /// <summary>
    /// Detaches the current view model's handlers. Repeated calls are ignored while the view is
    /// already detached.
    /// </summary>
    void Detach();
}
