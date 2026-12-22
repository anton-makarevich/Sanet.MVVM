using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;

namespace Sanet.MVVM.Core.Services;

/// <summary>
/// Renderer-independent base implementation of <see cref="INavigationService"/> that manages view
/// registration, view-model caching, and view creation.
/// </summary>
public abstract class NavigationServiceBase : INavigationService
{
    private readonly List<BaseViewModel> _viewModels = new();
    private readonly Dictionary<Type, Type> _viewModelViewDictionary = new();
    private readonly IServiceProvider _services;

    protected NavigationServiceBase(IServiceProvider services)
    {
        _services = services;
    }

    protected IServiceProvider Services => _services;

    /// <inheritdoc />
    public virtual void RegisterViews(Type view, Type viewModel)
    {
        _viewModelViewDictionary.Add(viewModel, view);
    }

    /// <inheritdoc />
    public virtual T? GetNewViewModel<T>() where T : BaseViewModel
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
    public virtual async Task<T?> GetNewViewModelAsync<T>() where T : BaseViewModel
    {
        var cachedViewModel = _viewModels.OfType<T>().FirstOrDefault();
        if (cachedViewModel != null)
        {
            _viewModels.Remove(cachedViewModel);
            await DisposeViewModelAsync(cachedViewModel);
        }

        return _viewModels.OfType<T>().FirstOrDefault() ?? CreateViewModel<T>();
    }

    /// <inheritdoc />
    public virtual T? GetViewModel<T>() where T : BaseViewModel
    {
        var cachedViewModel = _viewModels.OfType<T>().FirstOrDefault();
        return cachedViewModel ?? CreateViewModel<T>();
    }

    /// <inheritdoc />
    public virtual bool HasViewModel<T>() where T : BaseViewModel
    {
        return _viewModels.OfType<T>().Any();
    }

    /// <inheritdoc />
    public virtual Task NavigateToViewModelAsync<T>() where T : BaseViewModel
    {
        var viewModel = GetViewModel<T>()
            ?? throw new InvalidOperationException($"ViewModel of type {typeof(T).FullName} is not registered");
        return NavigateToViewModelAsync(viewModel);
    }

    /// <inheritdoc />
    public abstract Task NavigateToViewModelAsync<T>(T viewModel) where T : BaseViewModel;

    /// <inheritdoc />
    public virtual Task ShowViewModelAsync<T>(T viewModel) where T : BaseViewModel
    {
        return NavigateToViewModelAsync(viewModel);
    }

    /// <inheritdoc />
    public virtual Task ShowViewModelAsync<T>() where T : BaseViewModel
    {
        return NavigateToViewModelAsync<T>();
    }

    /// <inheritdoc />
    public virtual Task<TResult> ShowViewModelForResultAsync<T, TResult>()
        where T : BaseViewModel, IResultProvider<TResult>
    {
        var viewModel = GetViewModel<T>()
            ?? throw new InvalidOperationException($"ViewModel of type {typeof(T).FullName} is not registered");
        return ShowViewModelForResultAsync<T, TResult>(viewModel);
    }

    /// <inheritdoc />
    public abstract Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel)
        where T : BaseViewModel, IResultProvider<TResult>;

    /// <inheritdoc />
    public abstract Task NavigateBackAsync();

    /// <inheritdoc />
    public abstract Task CloseAsync();

    /// <inheritdoc />
    public abstract Task NavigateToRootAsync();

    /// <inheritdoc />
    public abstract Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[] actions);

    /// <summary>
    /// Creates the view registered for <paramref name="viewModel"/> and assigns its
    /// <see cref="IBaseView.ViewModel"/>.
    /// </summary>
    protected virtual IBaseView CreateView(BaseViewModel viewModel)
    {
        var viewModelType = viewModel.GetType();
        if (!_viewModelViewDictionary.TryGetValue(viewModelType, out var viewType))
        {
            throw new InvalidOperationException(
                $"View for view model type {viewModelType.FullName} is not registered");
        }

        if (Activator.CreateInstance(viewType) is not IBaseView view)
        {
            throw new InvalidOperationException(
                $"View type {viewType.FullName} registered for view model type {viewModelType.FullName} does not implement {nameof(IBaseView)}");
        }

        view.ViewModel = viewModel;
        return view;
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
}
