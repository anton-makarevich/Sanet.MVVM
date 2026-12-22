using Gum.Forms.Controls;

namespace Sanet.MVVM.Navigation.Gum;

/// <summary>
/// Renderer-agnostic host contract used by <see cref="GumNavigationService"/> to display Gum Forms
/// screens and overlays.
/// </summary>
/// <remarks>
/// The renderer or game host owns this object. MonoGame/Gum visuals must only be created or mutated
/// on the Gum/game-loop thread, so <see cref="CurrentScreen"/>, <see cref="ShowOverlay"/>, and
/// <see cref="RemoveOverlay"/> are invoked by the navigation service inside a callback passed to
/// <see cref="InvokeAsync"/>. Implementations should not assume a synchronization context is set.
/// </remarks>
public interface IGumNavigationHost
{
    /// <summary>
    /// Gets or sets the screen currently shown by the host. Setting the value to
    /// <see langword="null"/> clears the current screen.
    /// </summary>
    FrameworkElement? CurrentScreen { get; set; }

    /// <summary>
    /// Shows <paramref name="content"/> in a modal overlay above the current screen with a dimmed,
    /// hit-test-blocking backdrop.
    /// </summary>
    /// <param name="content">The overlay content element to display.</param>
    /// <remarks>
    /// If this method throws, it must roll back any partially presented backdrop or content before
    /// propagating the exception.
    /// </remarks>
    void ShowOverlay(FrameworkElement content);

    /// <summary>
    /// Removes a previously shown overlay and its backdrop.
    /// </summary>
    /// <param name="content">The overlay content element previously passed to <see cref="ShowOverlay"/>.</param>
    /// <remarks>
    /// If this method throws, the host must still complete the removal (or otherwise leave no overlay
    /// or input-blocking backdrop behind); the navigation service does not retry cleanup.
    /// </remarks>
    void RemoveOverlay(FrameworkElement content);

    /// <summary>
    /// Runs <paramref name="action"/> on the Gum/game-loop thread and returns a task that completes
    /// after the action has run.
    /// </summary>
    /// <param name="action">The UI operation to execute on the game-loop thread.</param>
    /// <returns>A task that completes after <paramref name="action"/> finishes.</returns>
    Task InvokeAsync(Action action);
}
