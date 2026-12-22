using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.ViewModels;

namespace Sanet.MVVM.Core.Services;

public interface INavigationService
{
    T? GetNewViewModel<T>() where T : BaseViewModel;

    /// <summary>
    /// Removes any cached ViewModel of type <typeparamref name="T"/> and awaits its disposal
    /// (async or sync, as implemented), then returns a freshly created instance. If another
    /// caller caches an instance of <typeparamref name="T"/> while disposal is pending, that
    /// cached instance is returned instead of creating another one.
    /// </summary>
    Task<T?> GetNewViewModelAsync<T>() where T : BaseViewModel;

    T? GetViewModel<T>() where T : BaseViewModel;
    bool HasViewModel<T>() where T : BaseViewModel;

    Task NavigateToViewModelAsync<T>(T viewModel) where T : BaseViewModel;
    Task NavigateToViewModelAsync<T>() where T : BaseViewModel;

    Task ShowViewModelAsync<T>(T viewModel) where T : BaseViewModel;
    Task ShowViewModelAsync<T>() where T : BaseViewModel;

    Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel) where T : BaseViewModel, IResultProvider<TResult>;
    Task<TResult> ShowViewModelForResultAsync<T, TResult>() where T : BaseViewModel, IResultProvider<TResult>;

    Task NavigateBackAsync();
    Task CloseAsync();
    Task NavigateToRootAsync();

    void RegisterViews(Type view, Type viewModel);

    /// <summary>
    /// Displays a modal dialog with a title, description, and action buttons.
    /// </summary>
    Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[] actions);
}

