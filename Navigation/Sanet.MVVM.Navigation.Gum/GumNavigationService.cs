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
public class GumNavigationService : INavigationService
{
    private readonly IServiceProvider _services;
    private readonly IGumNavigationHost _host;
    private readonly IGumActionDialogFactory _actionDialogFactory;
    private readonly List<BaseViewModel> _viewModels = new();
    private readonly Dictionary<Type, Type> _viewModelViewDictionary = new();
    private readonly Stack<NavigationEntry> _backViewStack = new();
    private readonly HashSet<FrameworkElement> _attachedFallbackViews = new();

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
    {
        _services = services;
        _host = host;
        _actionDialogFactory = actionDialogFactory;
    }

    /// <inheritdoc />
    public void RegisterViews(Type view, Type viewModel)
    {
        _viewModelViewDictionary.Add(viewModel, view);
    }

    /// <inheritdoc />
    public T? GetNewViewModel<T>() where T : BaseViewModel
    {
        var cachedViewModel = _viewModels.OfType<T>().FirstOrDefault();
        if (cachedViewModel != null)
        {
            _viewModels.Remove(cachedViewModel);
            DisposeViewModel(cachedViewModel);
        }

        return CreateViewModel<T>();
    }

    /// <inheritdoc />
    public async Task<T?> GetNewViewModelAsync<T>() where T : BaseViewModel
    {
        var cachedViewModel = _viewModels.OfType<T>().FirstOrDefault();
        if (cachedViewModel != null)
        {
            _viewModels.Remove(cachedViewModel);
            await DisposeViewModelAsync(cachedViewModel);
        }

        return CreateViewModel<T>();
    }

    /// <inheritdoc />
    public T? GetViewModel<T>() where T : BaseViewModel
    {
        var cachedViewModel = _viewModels.OfType<T>().FirstOrDefault();
        return cachedViewModel ?? CreateViewModel<T>();
    }

    /// <inheritdoc />
    public bool HasViewModel<T>() where T : BaseViewModel
    {
        return _viewModels.OfType<T>().Any();
    }

    /// <inheritdoc />
    public Task NavigateToViewModelAsync<T>(T viewModel) where T : BaseViewModel
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        return _host.InvokeAsync(() => OpenViewModel(viewModel));
    }

    /// <inheritdoc />
    public Task NavigateToViewModelAsync<T>() where T : BaseViewModel
    {
        var viewModel = GetViewModel<T>();
        if (viewModel == null)
        {
            throw new InvalidOperationException($"ViewModel of type {typeof(T).FullName} is not registered");
        }

        return NavigateToViewModelAsync(viewModel);
    }

    /// <inheritdoc />
    public Task ShowViewModelAsync<T>(T viewModel) where T : BaseViewModel
    {
        return NavigateToViewModelAsync(viewModel);
    }

    /// <inheritdoc />
    public Task ShowViewModelAsync<T>() where T : BaseViewModel
    {
        return NavigateToViewModelAsync<T>();
    }

    /// <inheritdoc />
    public async Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel)
        where T : BaseViewModel, IResultProvider<TResult>
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        NavigationEntry? entry = null;
        var overlayShown = false;

        await _host.InvokeAsync(() =>
        {
            viewModel.SetNavigationService(this);
            var createdEntry = CreateView(viewModel);
            entry = createdEntry;
            AttachEntry(createdEntry);

            try
            {
                _host.ShowOverlay(createdEntry.Element);
                overlayShown = true;
            }
            catch
            {
                DetachEntry(createdEntry);
                entry = null;
                throw;
            }
        });

        try
        {
            return await viewModel.GetResultAsync();
        }
        finally
        {
            if (entry != null)
            {
                var entryToRemove = entry;
                var wasShown = overlayShown;
                await _host.InvokeAsync(() =>
                {
                    DetachEntry(entryToRemove);
                    if (wasShown)
                    {
                        _host.RemoveOverlay(entryToRemove.Element);
                    }
                });
            }
        }
    }

    /// <inheritdoc />
    public Task<TResult> ShowViewModelForResultAsync<T, TResult>()
        where T : BaseViewModel, IResultProvider<TResult>
    {
        var viewModel = GetViewModel<T>();
        if (viewModel == null)
        {
            throw new InvalidOperationException($"ViewModel of type {typeof(T).FullName} is not registered");
        }

        return ShowViewModelForResultAsync<T, TResult>(viewModel);
    }

    /// <inheritdoc />
    public Task NavigateBackAsync()
    {
        return _host.InvokeAsync(GoBack);
    }

    /// <inheritdoc />
    public Task CloseAsync()
    {
        return _host.InvokeAsync(() =>
        {
            var currentElement = _host.CurrentScreen;
            if (currentElement == null)
            {
                return;
            }

            DetachEntry(CreateEntry(currentElement));
            _host.CurrentScreen = null;
        });
    }

    /// <inheritdoc />
    public Task NavigateToRootAsync()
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

            try
            {
                AttachEntry(rootEntry);
                _host.CurrentScreen = rootEntry.Element;
            }
            catch
            {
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
    public async Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[] actions)
    {
        IGumActionDialog? dialog = null;
        var overlayShown = false;

        await _host.InvokeAsync(() =>
        {
            var createdDialog = _actionDialogFactory.Create(title, description, actions ?? Array.Empty<UiAction>());
            dialog = createdDialog;

            try
            {
                _host.ShowOverlay(createdDialog.Content);
                overlayShown = true;
            }
            catch
            {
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

    private T? CreateViewModel<T>() where T : BaseViewModel
    {
        if (_services.GetService(typeof(T)) is not T viewModel)
        {
            return null;
        }

        viewModel.SetNavigationService(this);
        _viewModels.Add(viewModel);
        return viewModel;
    }

    private static async Task DisposeViewModelAsync(BaseViewModel viewModel)
    {
        try
        {
            if (viewModel is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }
            else
            {
                // ReSharper disable once SuspiciousTypeConversion.Global
                (viewModel as IDisposable)?.Dispose();
            }
        }
        catch
        {
            // Teardown failures must not block navigation.
        }
    }

    private static void DisposeViewModel(BaseViewModel viewModel)
    {
        try
        {
            if (viewModel is IAsyncDisposable asyncDisposable)
            {
                var disposal = asyncDisposable.DisposeAsync();
                if (disposal.IsCompleted)
                {
                    disposal.GetAwaiter().GetResult();
                }
                else
                {
                    _ = ObserveDisposalAsync(disposal);
                }
            }
            else
            {
                // ReSharper disable once SuspiciousTypeConversion.Global
                (viewModel as IDisposable)?.Dispose();
            }
        }
        catch
        {
            // Teardown failures must not block navigation.
        }
    }

    private static async Task ObserveDisposalAsync(ValueTask disposal)
    {
        try
        {
            await disposal;
        }
        catch
        {
            // Teardown failures must not block navigation.
        }
    }

    private void OpenViewModel(BaseViewModel viewModel)
    {
        viewModel.SetNavigationService(this);
        var newEntry = CreateView(viewModel);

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
            if (newEntryAttached)
            {
                DetachEntry(newEntry);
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

        try
        {
            AttachEntry(previousEntry);
            _host.CurrentScreen = previousEntry.Element;
        }
        catch
        {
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

    private NavigationEntry CreateView(BaseViewModel viewModel)
    {
        var viewModelType = viewModel.GetType();
        if (!_viewModelViewDictionary.TryGetValue(viewModelType, out var viewType))
        {
            throw new InvalidOperationException(
                $"View for view model type {viewModelType.FullName} is not registered");
        }

        var viewInstance = Activator.CreateInstance(viewType);
        if (viewInstance is not IBaseView view)
        {
            throw new InvalidOperationException(
                $"View type {viewType.FullName} registered for view model type {viewModelType.FullName} does not implement {nameof(IBaseView)}");
        }

        if (viewInstance is not FrameworkElement element)
        {
            throw new InvalidOperationException(
                $"View type {viewType.FullName} registered for view model type {viewModelType.FullName} is not a Gum Forms {nameof(FrameworkElement)}");
        }

        view.ViewModel = viewModel;
        return new NavigationEntry(element, view, viewModel);
    }

    private static NavigationEntry CreateEntry(FrameworkElement element)
    {
        var view = element as IBaseView;
        return new NavigationEntry(element, view, view?.ViewModel as BaseViewModel);
    }

    private void AttachEntry(NavigationEntry entry)
    {
        var lifecycle = GetLifecycle(entry);
        if (lifecycle != null)
        {
            lifecycle.Attach();
            return;
        }

        var viewModel = entry.ViewModel;
        if (viewModel == null || !_attachedFallbackViews.Add(entry.Element))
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
            lifecycle.Detach();
            return;
        }

        var viewModel = entry.ViewModel;
        if (viewModel == null || !_attachedFallbackViews.Remove(entry.Element))
        {
            return;
        }

        viewModel.DetachHandlers();
    }

    private static IGumViewLifecycle? GetLifecycle(NavigationEntry entry)
    {
        return entry.Element as IGumViewLifecycle ?? entry.View as IGumViewLifecycle;
    }

    private sealed record NavigationEntry(FrameworkElement Element, IBaseView? View, BaseViewModel? ViewModel);
}
