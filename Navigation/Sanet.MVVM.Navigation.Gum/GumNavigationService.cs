using Gum.Forms.Controls;
using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.Services;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;
using Sanet.MVVM.Navigation.Gum.Internal;
using Sanet.MVVM.Views.Gum;

namespace Sanet.MVVM.Navigation.Gum;

/// <summary>
/// <see cref="INavigationService"/> implementation for Gum Forms hosts.
/// </summary>
/// <remarks>
/// The host supplies an <see cref="IGumNavigationHost"/> that owns the current Gum Forms screen,
/// modal overlay presentation, and marshalling to the Gum/game-loop thread.
/// </remarks>
public class GumNavigationService : NavigationServiceBase
{
    private readonly IGumNavigationHost _host;
    private readonly IGumActionDialogFactory _actionDialogFactory;
    private readonly Stack<NavigationEntry> _backViewStack = new();
    private readonly HashSet<FrameworkElement> _attachedFallbackViews = new();
    private readonly HashSet<FrameworkElement> _detachFailedViews = new();
    private bool _hasRecordedInitialHostScreen;

    /// <summary>
    /// Initializes a new instance of the <see cref="GumNavigationService"/> class.
    /// </summary>
    /// <param name="services">The service provider used to resolve view models.</param>
    /// <param name="host">The renderer/game host that displays screens and overlays.</param>
    public GumNavigationService(IServiceProvider services, IGumNavigationHost host)
        : this(services, host, new GumActionDialogFactory())
    {
    }

    internal GumNavigationService(
        IServiceProvider services,
        IGumNavigationHost host,
        IGumActionDialogFactory actionDialogFactory)
        : base(services)
    {
        _host = host;
        _actionDialogFactory = actionDialogFactory;
    }

    /// <inheritdoc />
    public override Task NavigateToViewModelAsync<T>(T viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        return _host.InvokeAsync(() => OpenViewModel(viewModel));
    }

    /// <inheritdoc />
    public override async Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        NavigationEntry? entry = null;
        var overlayShown = false;

        await _host.InvokeAsync(() =>
        {
            viewModel.SetNavigationService(this);
            var createdEntry = CreateNavigationEntry(viewModel);
            entry = createdEntry;
            AttachEntry(createdEntry);

            try
            {
                _host.ShowOverlay(createdEntry.Element);
                overlayShown = true;
            }
            catch
            {
                try
                {
                    DetachEntry(createdEntry);
                }
                catch
                {
                    // Preserve the overlay presentation failure.
                }

                ReleaseEntryTracking(createdEntry);
                entry = null;
                throw;
            }
        });

        TResult result;
        try
        {
            result = await viewModel.GetResultAsync();
        }
        catch
        {
            await CleanupResultOverlayAsync(entry, overlayShown, suppressCleanupFailure: true);
            throw;
        }

        await CleanupResultOverlayAsync(entry, overlayShown, suppressCleanupFailure: false);
        return result;
    }

    /// <inheritdoc />
    public override Task NavigateBackAsync()
    {
        return _host.InvokeAsync(GoBack);
    }

    /// <inheritdoc />
    public override Task CloseAsync()
    {
        return _host.InvokeAsync(() =>
        {
            var currentElement = _host.CurrentScreen;
            if (currentElement == null)
            {
                return;
            }

            var currentEntry = CreateEntry(currentElement);
            DetachEntry(currentEntry);
            try
            {
                _host.CurrentScreen = null;
            }
            catch (Exception clearException)
            {
                try
                {
                    AttachEntry(currentEntry);
                    _host.CurrentScreen = currentEntry.Element;
                }
                catch (Exception restoreException)
                {
                    throw new AggregateException(
                        "Screen clear failed and restoring the current screen also failed.",
                        clearException,
                        restoreException);
                }

                throw;
            }
        });
    }

    /// <inheritdoc />
    public override Task NavigateToRootAsync()
    {
        return _host.InvokeAsync(() =>
        {
            if (_backViewStack.Count == 0)
            {
                return;
            }

            var rootEntry = _backViewStack.Last();
            var currentElement = _host.CurrentScreen;
            NavigationEntry? currentEntry = currentElement == null ? null : CreateEntry(currentElement);

            if (currentEntry != null)
            {
                DetachEntry(currentEntry);
            }

            var rootEntryAttached = false;
            try
            {
                AttachEntry(rootEntry);
                rootEntryAttached = true;
                _host.CurrentScreen = rootEntry.Element;
            }
            catch
            {
                try
                {
                    if (rootEntryAttached)
                    {
                        DetachEntry(rootEntry);
                    }
                }
                catch
                {
                    // Preserve the original navigation failure.
                }

                if (currentEntry != null)
                {
                    try
                    {
                        AttachEntry(currentEntry);
                        _host.CurrentScreen = currentEntry.Element;
                    }
                    catch
                    {
                        // Preserve the original navigation failure.
                    }
                }

                throw;
            }

            _backViewStack.Clear();
        });
    }

    /// <inheritdoc />
    public override async Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[]? actions)
    {
        IGumActionDialog? dialog = null;
        var overlayShown = false;

        await _host.InvokeAsync(() =>
        {
            var createdDialog = _actionDialogFactory.Create(title, description, actions ?? []);
            dialog = createdDialog;

            try
            {
                _host.ShowOverlay(createdDialog.Content);
                overlayShown = true;
                createdDialog.Content.IsFocused = true;
            }
            catch
            {
                if (overlayShown)
                {
                    _host.RemoveOverlay(createdDialog.Content);
                }

                dialog = null;
                throw;
            }
        });

        try
        {
            return await dialog!.GetResultAsync();
        }
        finally
        {
            if (dialog != null)
            {
                var dialogToRemove = dialog;
                var wasShown = overlayShown;
                await _host.InvokeAsync(() =>
                {
                    if (wasShown)
                    {
                        _host.RemoveOverlay(dialogToRemove.Content);
                    }
                });
            }
        }
    }

    private void OpenViewModel(BaseViewModel viewModel)
    {
        viewModel.SetNavigationService(this);
        var newEntry = CreateNavigationEntry(viewModel);

        var currentElement = _host.CurrentScreen;
        var currentEntry = currentElement == null ? null : CreateEntry(currentElement);

        if (currentEntry != null)
        {
            DetachEntry(currentEntry);
        }

        var newEntryAttached = false;
        try
        {
            AttachEntry(newEntry);
            newEntryAttached = true;
            _host.CurrentScreen = newEntry.Element;
        }
        catch
        {
            try
            {
                if (newEntryAttached)
                {
                    DetachEntry(newEntry);
                }
            }
            catch
            {
                // Preserve the original navigation failure.
            }
            finally
            {
                ReleaseEntryTracking(newEntry);
            }

            if (currentEntry != null)
            {
                try
                {
                    AttachEntry(currentEntry);
                    _host.CurrentScreen = currentEntry.Element;
                }
                catch
                {
                    // Preserve the original navigation failure.
                }
            }

            throw;
        }

        if (currentEntry != null)
        {
            _backViewStack.Push(currentEntry);
        }
    }

    private void GoBack()
    {
        if (_backViewStack.Count == 0)
        {
            return;
        }

        var previousEntry = _backViewStack.Peek();
        var currentElement = _host.CurrentScreen;
        var currentEntry = currentElement == null ? null : CreateEntry(currentElement);

        if (currentEntry != null)
        {
            DetachEntry(currentEntry);
        }

        var previousEntryAttached = false;
        try
        {
            AttachEntry(previousEntry);
            previousEntryAttached = true;
            _host.CurrentScreen = previousEntry.Element;
        }
        catch
        {
            try
            {
                if (previousEntryAttached)
                {
                    DetachEntry(previousEntry);
                }
            }
            catch
            {
                // Preserve the original navigation failure.
            }

            if (currentEntry != null)
            {
                try
                {
                    AttachEntry(currentEntry);
                    _host.CurrentScreen = currentEntry.Element;
                }
                catch
                {
                    // Preserve the original navigation failure.
                }
            }

            throw;
        }

        _backViewStack.Pop();
    }

    private NavigationEntry CreateNavigationEntry(BaseViewModel viewModel)
    {
        var view = CreateView(viewModel);
        if (view is not FrameworkElement element)
        {
            throw new InvalidOperationException(
                $"View type {view.GetType().FullName} registered for view model type {viewModel.GetType().FullName} is not a Gum Forms {nameof(FrameworkElement)}");
        }

        return new NavigationEntry(element, view, viewModel);
    }

    private NavigationEntry CreateEntry(FrameworkElement element)
    {
        var view = element as IBaseView;
        var viewModel = view?.ViewModel as BaseViewModel;
        if (!_hasRecordedInitialHostScreen)
        {
            _hasRecordedInitialHostScreen = true;
            if (viewModel != null && element is not IGumViewLifecycle && view is not IGumViewLifecycle)
            {
                _attachedFallbackViews.Add(element);
            }
        }

        return new NavigationEntry(element, view, viewModel);
    }

    private async Task CleanupResultOverlayAsync(
        NavigationEntry? entry,
        bool overlayShown,
        bool suppressCleanupFailure)
    {
        if (entry == null)
        {
            return;
        }

        try
        {
            await _host.InvokeAsync(() =>
            {
                try
                {
                    DetachEntry(entry);
                }
                catch
                {
                    // Teardown failures must not replace the result or its failure.
                }
                finally
                {
                    if (overlayShown)
                    {
                        _host.RemoveOverlay(entry.Element);
                    }
                }
            });
        }
        catch when (suppressCleanupFailure)
        {
            // Preserve the result failure.
        }
        finally
        {
            ReleaseEntryTracking(entry);
        }
    }

    private void ReleaseEntryTracking(NavigationEntry entry)
    {
        _attachedFallbackViews.Remove(entry.Element);
        _detachFailedViews.Remove(entry.Element);
    }

    private void AttachEntry(NavigationEntry entry)
    {
        var lifecycle = GetLifecycle(entry);
        if (lifecycle != null)
        {
            if (_detachFailedViews.Contains(entry.Element))
            {
                lifecycle.Detach();
                _detachFailedViews.Remove(entry.Element);
            }

            lifecycle.Attach();
            return;
        }

        var viewModel = entry.ViewModel;
        if (viewModel == null)
        {
            return;
        }

        if (_detachFailedViews.Contains(entry.Element))
        {
            viewModel.DetachHandlers();
            _detachFailedViews.Remove(entry.Element);
            _attachedFallbackViews.Remove(entry.Element);
        }

        if (!_attachedFallbackViews.Add(entry.Element))
        {
            return;
        }

        try
        {
            viewModel.AttachHandlers();
        }
        catch
        {
            _attachedFallbackViews.Remove(entry.Element);
            throw;
        }
    }

    private void DetachEntry(NavigationEntry entry)
    {
        var lifecycle = GetLifecycle(entry);
        if (lifecycle != null)
        {
            try
            {
                lifecycle.Detach();
            }
            catch
            {
                _detachFailedViews.Add(entry.Element);
                throw;
            }

            _detachFailedViews.Remove(entry.Element);
            return;
        }

        var viewModel = entry.ViewModel;
        if (viewModel == null || !_attachedFallbackViews.Contains(entry.Element))
        {
            return;
        }

        try
        {
            viewModel.DetachHandlers();
        }
        catch
        {
            _detachFailedViews.Add(entry.Element);
            throw;
        }

        _attachedFallbackViews.Remove(entry.Element);
        _detachFailedViews.Remove(entry.Element);
    }

    private static IGumViewLifecycle? GetLifecycle(NavigationEntry entry)
    {
        return entry.Element as IGumViewLifecycle ?? entry.View as IGumViewLifecycle;
    }

    private sealed record NavigationEntry(FrameworkElement Element, IBaseView? View, BaseViewModel? ViewModel);
}
