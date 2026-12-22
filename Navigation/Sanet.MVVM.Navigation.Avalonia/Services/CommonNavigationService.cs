using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.Services;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;
using Sanet.MVVM.Navigation.Avalonia.Views;

namespace Sanet.MVVM.Navigation.Avalonia.Services;

public abstract class CommonNavigationService : NavigationServiceBase
{
    private readonly Stack<IBaseView> _backViewStack = new();

    protected CommonNavigationService(IServiceProvider container) : base(container)
    {
    }

    private Task OpenViewModelAsync<T>(T viewModel)
        where T : BaseViewModel
    {
        return Dispatcher.UIThread.InvokeAsync(() =>
        {
            var view = CreateView(viewModel);
            var rootView = GetCurrentView();
            if (rootView == null) return;
            _backViewStack.Push(rootView);
            SetMainWindowContent(view);
        }).GetTask();
    }

    protected abstract IBaseView? GetCurrentView();
    protected abstract void SetMainWindowContent(IBaseView view);

    public override Task CloseAsync()
    {
        throw new NotImplementedException();
    }

    public override Task NavigateBackAsync()
    {
        return Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_backViewStack.Count > 0)
            {
                var view = _backViewStack.Pop();
                SetMainWindowContent(view);
            }
        }).GetTask();
    }

    public override Task NavigateToRootAsync()
    {
        return Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_backViewStack.Count > 0)
            {
                var view = _backViewStack.ToList()[_backViewStack.Count - 1];
                SetMainWindowContent(view);
            }
        }).GetTask();
    }

    public override Task NavigateToViewModelAsync<T>(T viewModel)
    {
        return OpenViewModelAsync(viewModel);
    }

    public override async Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel)
    {
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var currentView = GetCurrentView();
            if (currentView is not Control currentViewControl)
                throw new InvalidOperationException("Unable to find current view");

            // Find the TopLevel
            var topLevel = TopLevel.GetTopLevel(currentViewControl);
            if (topLevel == null)
                throw new InvalidOperationException("Unable to find TopLevel");

            // Create the view for the viewmodel
            var view = CreateView(viewModel);
            if (view is not Control viewControl)
                throw new InvalidOperationException($"View for {typeof(T)} is not a Control");

            // Find OverlayLayer
            var overlayLayer = OverlayLayer.GetOverlayLayer(topLevel);
            if (overlayLayer == null)
                throw new InvalidOperationException("Unable to find OverlayLayer for hosting the view");

            viewControl.MaxHeight = topLevel.Bounds.Height-20;
            viewControl.MaxWidth = topLevel.Bounds.Width-40;

            // Prepare hosting container
            var host = CreateHostPanel(topLevel.Bounds);
            host.Children.Add(viewControl);

            // Add to overlay
            overlayLayer.Children.Add(host);

            try
            {
                // Wait for result from viewmodel
                var result = await viewModel.GetResultAsync();
                return result;
            }
            finally
            {
                // Cleanup
                overlayLayer.Children.Remove(host);
            }
        });
    }

    public override async Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[] actions)
    {
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            // Get the current view to find the TopLevel
            var currentView = GetCurrentView();
            if (currentView is not Control control)
                return null;

            // Find the TopLevel
            var topLevel = TopLevel.GetTopLevel(control);
            if (topLevel == null)
                return null;

            // Create the dialog
            var dialog = new ActionDialog();
            dialog.Initialize(title, description, actions);

            // Find OverlayLayer (every TopLevel usually has one)
            var overlayLayer = OverlayLayer.GetOverlayLayer(topLevel);
            if (overlayLayer == null)
                throw new InvalidOperationException("Unable to find OverlayLayer for hosting the dialog");

            // Prepare hosting container
            var host = CreateHostPanel(topLevel.Bounds);
            host.Children.Add(dialog);

            // Add to overlay
            overlayLayer.Children.Add(host);

            try
            {
                // Wait for result from dialog
                var result = await dialog.GetResultAsync();
                return result;
            }
            finally
            {
                // Cleanup
                overlayLayer.Children.Remove(host);
            }
        });
    }

    private Panel CreateHostPanel(Rect bounds)
    {
        return new Panel
        {
            Height = bounds.Height,
            Width = bounds.Width,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)),
            IsHitTestVisible = true
        };
    }
}
