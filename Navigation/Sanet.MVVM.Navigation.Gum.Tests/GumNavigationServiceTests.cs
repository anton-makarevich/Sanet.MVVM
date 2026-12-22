using System.Windows.Input;
using Gum.Forms.Controls;
using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;
using Sanet.MVVM.Navigation.Gum.Internal;
using Sanet.MVVM.Views.Gum;

namespace Sanet.MVVM.Navigation.Gum.Tests;

public class GumNavigationServiceTests
{
    private readonly TestServiceProvider _provider = new();
    private readonly FakeGumNavigationHost _host = new();
    private readonly FakeActionDialogFactory _actionDialogFactory = new();
    private readonly GumNavigationService _sut;

    public GumNavigationServiceTests()
    {
        _sut = new GumNavigationService(_provider, _host, _actionDialogFactory);
    }

    [Fact]
    public void RegisterViewsThrowsOnDuplicateViewModelRegistration()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));

        Assert.Throws<ArgumentException>(
            () => _sut.RegisterViews(typeof(PlainTestView), typeof(FirstVm)));
    }

    [Fact]
    public void GetViewModelCreatesCachesSetsNavigationServiceAndDoesNotDuplicateCacheEntries()
    {
        _provider.Register(() => new SyncDisposableVm());

        var first = _sut.GetViewModel<SyncDisposableVm>();

        Assert.NotNull(first);
        Assert.Same(_sut, first.NavigationService);
        Assert.True(_sut.HasViewModel<SyncDisposableVm>());
        Assert.Same(first, _sut.GetViewModel<SyncDisposableVm>());

        var second = _sut.GetNewViewModel<SyncDisposableVm>();

        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Equal(1, first.DisposeCount);

        var third = _sut.GetNewViewModel<SyncDisposableVm>();

        Assert.NotNull(third);
        Assert.NotSame(second, third);
        Assert.Equal(1, second.DisposeCount);
        Assert.Equal(1, first.DisposeCount);
    }

    [Fact]
    public void GetViewModelReturnsNullWhenProviderCannotResolveViewModel()
    {
        Assert.Null(_sut.GetViewModel<MissingProviderVm>());
        Assert.False(_sut.HasViewModel<MissingProviderVm>());
        Assert.Null(_sut.GetNewViewModel<MissingProviderVm>());
    }

    [Fact]
    public void GetNewViewModelDisposesExistingSynchronousAndAsynchronousViewModels()
    {
        _provider.Register(() => new SyncDisposableVm());
        var firstSync = _sut.GetNewViewModel<SyncDisposableVm>();
        var secondSync = _sut.GetNewViewModel<SyncDisposableVm>();
        Assert.NotNull(firstSync);
        Assert.NotNull(secondSync);
        Assert.Equal(1, firstSync.DisposeCount);
        Assert.NotSame(firstSync, secondSync);

        _provider.Register(() => new AsyncDisposableVm());
        var firstAsync = _sut.GetNewViewModel<AsyncDisposableVm>();
        var secondAsync = _sut.GetNewViewModel<AsyncDisposableVm>();
        Assert.NotNull(firstAsync);
        Assert.NotNull(secondAsync);
        Assert.Equal(1, firstAsync.DisposeAsyncCount);
        Assert.NotSame(firstAsync, secondAsync);

        _provider.Register(() => new BothDisposableVm());
        var firstBoth = _sut.GetNewViewModel<BothDisposableVm>();
        var secondBoth = _sut.GetNewViewModel<BothDisposableVm>();
        Assert.NotNull(firstBoth);
        Assert.NotNull(secondBoth);
        Assert.Equal(1, firstBoth.DisposeAsyncCount);
        Assert.Equal(0, firstBoth.DisposeCount);
        Assert.NotSame(firstBoth, secondBoth);
    }

    [Fact]
    public async Task GetNewViewModelAsyncDisposesExistingViewModelViaDisposeAsyncOrDispose()
    {
        _provider.Register(() => new AsyncDisposableVm());
        var firstAsync = await _sut.GetNewViewModelAsync<AsyncDisposableVm>();
        var secondAsync = await _sut.GetNewViewModelAsync<AsyncDisposableVm>();
        Assert.NotNull(firstAsync);
        Assert.NotNull(secondAsync);
        Assert.Equal(1, firstAsync.DisposeAsyncCount);
        Assert.NotSame(firstAsync, secondAsync);

        _provider.Register(() => new SyncDisposableVm());
        var firstSync = await _sut.GetNewViewModelAsync<SyncDisposableVm>();
        var secondSync = await _sut.GetNewViewModelAsync<SyncDisposableVm>();
        Assert.NotNull(firstSync);
        Assert.NotNull(secondSync);
        Assert.Equal(1, firstSync.DisposeCount);
        Assert.NotSame(firstSync, secondSync);

        _provider.Register(() => new BothDisposableVm());
        var firstBoth = await _sut.GetNewViewModelAsync<BothDisposableVm>();
        var secondBoth = await _sut.GetNewViewModelAsync<BothDisposableVm>();
        Assert.NotNull(firstBoth);
        Assert.NotNull(secondBoth);
        Assert.Equal(1, firstBoth.DisposeAsyncCount);
        Assert.Equal(0, firstBoth.DisposeCount);
        Assert.NotSame(firstBoth, secondBoth);
    }

    [Fact]
    public async Task GetNewViewModelAsyncWaitsForDisposeAsyncBeforeCreatingNewViewModel()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _provider.Register(() => new GatedAsyncDisposableVm(gate));
        var first = await _sut.GetNewViewModelAsync<GatedAsyncDisposableVm>();
        Assert.NotNull(first);

        var getNewTask = _sut.GetNewViewModelAsync<GatedAsyncDisposableVm>();
        await Task.Delay(50);

        Assert.Equal(1, first.DisposeAsyncCount);
        Assert.False(getNewTask.IsCompleted);

        gate.SetResult();
        var second = await getNewTask;

        Assert.NotNull(second);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void GetNewViewModelDoesNotBlockOnIncompleteAsyncDisposal()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _provider.Register(() => new GatedAsyncDisposableVm(gate));

        var first = _sut.GetNewViewModel<GatedAsyncDisposableVm>();
        var second = _sut.GetNewViewModel<GatedAsyncDisposableVm>();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Equal(1, first.DisposeAsyncCount);
        gate.SetResult();
    }

    [Fact]
    public async Task GetNewViewModelSwallowsDisposalFailures()
    {
        _provider.Register(() => new ThrowingSyncDisposableVm());
        var firstSync = _sut.GetNewViewModel<ThrowingSyncDisposableVm>();
        var secondSync = _sut.GetNewViewModel<ThrowingSyncDisposableVm>();
        Assert.NotNull(firstSync);
        Assert.NotNull(secondSync);
        Assert.NotSame(firstSync, secondSync);
        Assert.Equal(1, firstSync.DisposeCount);

        _provider.Register(() => new ThrowingAsyncDisposableVm());
        var firstAsync = await _sut.GetNewViewModelAsync<ThrowingAsyncDisposableVm>();
        var secondAsync = await _sut.GetNewViewModelAsync<ThrowingAsyncDisposableVm>();
        Assert.NotNull(firstAsync);
        Assert.NotNull(secondAsync);
        Assert.NotSame(firstAsync, secondAsync);
        Assert.Equal(1, firstAsync.DisposeAsyncCount);

        var firstAsyncSyncDispose = _sut.GetNewViewModel<ThrowingAsyncDisposableVm>();
        var secondAsyncSyncDispose = _sut.GetNewViewModel<ThrowingAsyncDisposableVm>();
        Assert.NotNull(firstAsyncSyncDispose);
        Assert.NotNull(secondAsyncSyncDispose);
        Assert.NotSame(firstAsyncSyncDispose, secondAsyncSyncDispose);
        Assert.Equal(1, firstAsyncSyncDispose.DisposeAsyncCount);
    }

    [Fact]
    public async Task NavigateToViewModelAsyncShowsViewAssignsViewModelSetsNavigationAndAttaches()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        var log = new List<string>();
        var viewModel = new FirstVm(log);

        await _sut.NavigateToViewModelAsync(viewModel);

        var view = Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        Assert.Same(viewModel, view.ViewModel);
        Assert.Same(viewModel, view.BindingContext);
        Assert.Same(_sut, viewModel.NavigationService);
        Assert.Equal(["attach:first"], log);
        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
        Assert.Equal(1, _host.ScreenSetInsideDispatchCount);
        Assert.Equal(0, _host.ScreenSetOutsideDispatchCount);
    }

    [Fact]
    public async Task ForwardBackAndRootNavigationRestoreViewsAndPairLifecycle()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        _sut.RegisterViews(typeof(LifecycleTestView<ThirdVm>), typeof(ThirdVm));
        var log = new List<string>();
        var first = new FirstVm(log);
        var second = new SecondVm(log);
        var third = new ThirdVm(log);

        await _sut.NavigateToViewModelAsync(first);
        var firstView = Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        Assert.Equal(["attach:first"], log);

        await _sut.NavigateToViewModelAsync(second);
        var secondView = Assert.IsType<LifecycleTestView<SecondVm>>(_host.CurrentScreen);
        Assert.Equal(["attach:first", "detach:first", "attach:second"], log);

        await _sut.NavigateToViewModelAsync(third);
        Assert.IsType<LifecycleTestView<ThirdVm>>(_host.CurrentScreen);
        Assert.Equal(
            ["attach:first", "detach:first", "attach:second", "detach:second", "attach:third"],
            log);

        await _sut.NavigateBackAsync();
        Assert.Same(secondView, _host.CurrentScreen);
        Assert.Same(second, secondView.ViewModel);
        Assert.Equal(
            [
                "attach:first", "detach:first", "attach:second", "detach:second", "attach:third",
                "detach:third", "attach:second"
            ],
            log);

        await _sut.NavigateBackAsync();
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Same(first, firstView.ViewModel);
        Assert.Equal(
            [
                "attach:first", "detach:first", "attach:second", "detach:second", "attach:third",
                "detach:third", "attach:second", "detach:second", "attach:first"
            ],
            log);

        await _sut.NavigateBackAsync();
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(9, log.Count);

        var secondAgain = new SecondVm(log);
        var thirdAgain = new ThirdVm(log);
        await _sut.NavigateToViewModelAsync(secondAgain);
        await _sut.NavigateToViewModelAsync(thirdAgain);
        log.Clear();

        await _sut.NavigateToRootAsync();

        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Same(first, firstView.ViewModel);
        Assert.Equal(["detach:third", "attach:first"], log);
        Assert.Equal(1, secondAgain.AttachCount);
        Assert.Equal(1, secondAgain.DetachCount);
        Assert.Equal(1, thirdAgain.AttachCount);
        Assert.Equal(1, thirdAgain.DetachCount);

        await _sut.NavigateBackAsync();
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(["detach:third", "attach:first"], log);
        Assert.False(_host.CurrentScreen is null);
        Assert.IsNotType<LifecycleTestView<ThirdVm>>(_host.CurrentScreen);
    }

    [Fact]
    public async Task NavigateBackAndNavigateToRootAreNoOpsWhenBackStackIsEmpty()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        var viewModel = new FirstVm();
        await _sut.NavigateToViewModelAsync(viewModel);
        var currentView = _host.CurrentScreen;

        await _sut.NavigateBackAsync();
        await _sut.NavigateToRootAsync();

        Assert.Same(currentView, _host.CurrentScreen);
        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public async Task NavigationFromInitialHostScreenPushesAndRestoresInitialScreen()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        var log = new List<string>();
        var initialViewModel = new FirstVm(log);
        var initialView = new LifecycleTestView<FirstVm> { ViewModel = initialViewModel };
        initialView.Attach();
        _host.InitializeScreen(initialView);
        var secondViewModel = new SecondVm(log);

        await _sut.NavigateToViewModelAsync(secondViewModel);

        Assert.IsType<LifecycleTestView<SecondVm>>(_host.CurrentScreen);
        Assert.Equal(["attach:first", "detach:first", "attach:second"], log);

        await _sut.NavigateBackAsync();

        Assert.Same(initialView, _host.CurrentScreen);
        Assert.Same(initialViewModel, initialView.ViewModel);
        Assert.Equal(
            ["attach:first", "detach:first", "attach:second", "detach:second", "attach:first"],
            log);
    }

    [Fact]
    public async Task PlainIBaseViewUsesFallbackViewModelLifecycleWithoutDoubleInvocation()
    {
        _sut.RegisterViews(typeof(PlainTestView), typeof(FirstVm));
        _sut.RegisterViews(typeof(PlainTestView), typeof(SecondVm));
        var log = new List<string>();
        var first = new FirstVm(log);
        var second = new SecondVm(log);

        await _sut.NavigateToViewModelAsync(first);
        var firstView = Assert.IsType<PlainTestView>(_host.CurrentScreen);
        Assert.Same(first, firstView.ViewModel);
        Assert.Equal(1, first.AttachCount);

        await _sut.NavigateToViewModelAsync(second);
        Assert.Same(second, Assert.IsType<PlainTestView>(_host.CurrentScreen).ViewModel);
        Assert.Equal(1, first.DetachCount);
        Assert.Equal(1, second.AttachCount);

        await _sut.NavigateBackAsync();
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(2, first.AttachCount);
        Assert.Equal(1, second.DetachCount);
        Assert.Equal(1, first.DetachCount);
    }

    [Fact]
    public async Task CloseAsyncDetachesAndClearsCurrentScreenWithoutTouchingBackStack()
    {
        await _sut.CloseAsync();

        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        var log = new List<string>();
        var first = new FirstVm(log);
        var second = new SecondVm(log);
        await _sut.NavigateToViewModelAsync(first);
        await _sut.NavigateToViewModelAsync(second);
        log.Clear();

        await _sut.CloseAsync();

        Assert.Null(_host.CurrentScreen);
        Assert.Equal(["detach:second"], log);
        Assert.Equal(1, second.DetachCount);
        Assert.Equal(1, first.AttachCount);

        await _sut.CloseAsync();
        Assert.Null(_host.CurrentScreen);
        Assert.Equal(["detach:second"], log);

        await _sut.NavigateBackAsync();
        Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        Assert.Equal(["detach:second", "attach:first"], log);
        Assert.Equal(2, first.AttachCount);
    }

    [Fact]
    public async Task NavigationThrowsInvalidOperationExceptionNamingUnregisteredViewModelType()
    {
        var viewModel = new UnregisteredVm();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.NavigateToViewModelAsync(viewModel));

        Assert.Contains(typeof(UnregisteredVm).FullName!, exception.Message);
        Assert.Null(_host.CurrentScreen);
    }

    [Fact]
    public void ParameterlessNavigationThrowsInvalidOperationExceptionNamingUnresolvableViewModelType()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => { _ = _sut.NavigateToViewModelAsync<MissingProviderVm>(); });

        Assert.Contains(typeof(MissingProviderVm).FullName!, exception.Message);
        Assert.Equal(0, _host.InvokeCallCount);
    }

    [Fact]
    public async Task ShowViewModelForResultThrowsInvalidOperationExceptionNamingUnregisteredViewModelType()
    {
        var viewModel = new ResultVm<string> { ResultTask = Task.FromResult("unused") };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(viewModel));

        Assert.Contains(typeof(ResultVm<string>).FullName!, exception.Message);
        Assert.Empty(_host.Overlays);
    }

    [Fact]
    public void ParameterlessShowViewModelForResultThrowsInvalidOperationExceptionNamingUnresolvableViewModelType()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => { _ = _sut.ShowViewModelForResultAsync<UnregisteredResultVm, string>(); });

        Assert.Contains(typeof(UnregisteredResultVm).FullName!, exception.Message);
    }

    [Fact]
    public async Task ShowViewModelForResultDisplaysOverlayAndCleansUpOnSuccessWithoutBackStackPush()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var log = new List<string>();
        var resultSource = new TaskCompletionSource<string>();
        var resultViewModel = new ResultVm<string>(log) { ResultTask = resultSource.Task };
        var initialViewModel = new FirstVm();
        var initialView = new LifecycleTestView<FirstVm> { ViewModel = initialViewModel };
        initialView.Attach();
        _host.InitializeScreen(initialView);

        var overlayTask = _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(resultViewModel);

        Assert.Single(_host.Overlays);
        var overlayView = Assert.IsType<LifecycleTestView<ResultVm<string>>>(_host.Overlays[0]);
        Assert.Same(resultViewModel, overlayView.ViewModel);
        Assert.Same(resultViewModel, overlayView.BindingContext);
        Assert.Same(_sut, resultViewModel.NavigationService);
        Assert.Equal(["attach:result"], log);
        Assert.Equal(1, resultViewModel.AttachCount);
        Assert.Same(initialView, _host.CurrentScreen);
        Assert.False(overlayTask.IsCompleted);
        Assert.Equal(1, _host.OverlayShowInsideDispatchCount);
        Assert.Equal(0, _host.OverlayShowOutsideDispatchCount);

        resultSource.SetResult("done");

        var result = await overlayTask;

        Assert.Equal("done", result);
        Assert.Empty(_host.Overlays);
        Assert.Equal(["attach:result", "detach:result"], log);
        Assert.Equal(1, resultViewModel.DetachCount);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
        Assert.Equal(0, _host.OverlayRemoveOutsideDispatchCount);

        await _sut.NavigateBackAsync();
        Assert.Same(initialView, _host.CurrentScreen);
    }

    [Fact]
    public async Task ShowViewModelForResultCleansUpOverlayWhenGetResultThrows()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var log = new List<string>();
        var resultViewModel = new ResultVm<string>(log)
        {
            ResultTask = Task.FromException<string>(new InvalidOperationException("result failed"))
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(resultViewModel));

        Assert.Equal("result failed", exception.Message);
        Assert.Empty(_host.Overlays);
        Assert.Equal(["attach:result", "detach:result"], log);
        Assert.Equal(1, resultViewModel.DetachCount);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task ShowViewModelForResultCleansUpOverlayWhenGetResultIsCanceled()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var log = new List<string>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var resultViewModel = new ResultVm<string>(log)
        {
            ResultTask = Task.FromCanceled<string>(cancellation.Token)
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(resultViewModel));

        Assert.Empty(_host.Overlays);
        Assert.Equal(["attach:result", "detach:result"], log);
        Assert.Equal(1, resultViewModel.DetachCount);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task ParameterlessShowViewModelForResultResolvesViewModelAndReturnsResult()
    {
        _provider.Register(() => new ResultVm<string> { ResultTask = Task.FromResult("result") });
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));

        var result = await _sut.ShowViewModelForResultAsync<ResultVm<string>, string>();

        Assert.Equal("result", result);
        Assert.Empty(_host.Overlays);
        var viewModel = _sut.GetViewModel<ResultVm<string>>();
        Assert.NotNull(viewModel);
        Assert.Same(_sut, viewModel.NavigationService);
        Assert.True(_sut.HasViewModel<ResultVm<string>>());
        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public async Task AskForActionShowsDialogOverlayReturnsSelectionAndDoesNotExecuteCommand()
    {
        var command = new RecordingCommand();
        var actions = new[]
        {
            new UiAction { Title = "Yes", Command = command },
            new UiAction { Title = "No" }
        };

        var task = _sut.AskForActionAsync("Confirm", "Proceed?", actions);

        Assert.Equal(1, _actionDialogFactory.CreateCount);
        Assert.Equal("Confirm", _actionDialogFactory.LastTitle);
        Assert.Equal("Proceed?", _actionDialogFactory.LastDescription);
        Assert.NotNull(_actionDialogFactory.LastActions);
        Assert.Equal(2, _actionDialogFactory.LastActions!.Count);
        Assert.Same(actions[0], _actionDialogFactory.LastActions[0]);
        Assert.Same(actions[1], _actionDialogFactory.LastActions[1]);
        Assert.Single(_host.Overlays);
        Assert.Same(_actionDialogFactory.Dialog.Content, _host.Overlays[0]);
        Assert.True(_actionDialogFactory.Dialog.Content.IsFocused);
        Assert.False(task.IsCompleted);
        Assert.Equal(1, _host.OverlayShowInsideDispatchCount);
        Assert.Equal(0, _host.OverlayShowOutsideDispatchCount);

        _actionDialogFactory.Dialog.Complete(actions[0]);

        var result = await task;

        Assert.Same(actions[0], result);
        Assert.Equal(0, command.ExecuteCount);
        Assert.Empty(_host.Overlays);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
        Assert.Equal(0, _host.OverlayRemoveOutsideDispatchCount);
    }

    [Fact]
    public async Task AskForActionReturnsNullWhenCanceled()
    {
        var command = new RecordingCommand();
        var action = new UiAction { Title = "Yes", Command = command };

        var task = _sut.AskForActionAsync("Confirm", "Proceed?", action);
        _actionDialogFactory.Dialog.Cancel();

        var result = await task;

        Assert.Null(result);
        Assert.Equal(0, command.ExecuteCount);
        Assert.Empty(_host.Overlays);
    }

    [Fact]
    public async Task AskForActionCleansUpOverlayWhenDialogFails()
    {
        var task = _sut.AskForActionAsync("Confirm", "Proceed?", new UiAction { Title = "Yes" });
        _actionDialogFactory.Dialog.Fail(new InvalidOperationException("dialog failed"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => task);

        Assert.Equal("dialog failed", exception.Message);
        Assert.Empty(_host.Overlays);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task NavigationMarshalsThroughHostAndCompletesAfterHostRunsAction()
    {
        _host.AutoRun = false;
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        var log = new List<string>();
        var viewModel = new FirstVm(log);

        var navigationTask = _sut.NavigateToViewModelAsync(viewModel);

        Assert.False(navigationTask.IsCompleted);
        Assert.Equal(1, _host.InvokeCallCount);
        Assert.Equal(1, _host.PendingCount);
        Assert.Null(_host.CurrentScreen);
        Assert.Empty(log);

        _host.RunNextPending();

        Assert.True(navigationTask.IsCompletedSuccessfully);
        await navigationTask;
        Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        Assert.Equal(["attach:first"], log);
        Assert.Equal(1, _host.ScreenSetInsideDispatchCount);
        Assert.Equal(0, _host.ScreenSetOutsideDispatchCount);
    }

    [Fact]
    public async Task NavigationFailurePropagatesThroughHostTask()
    {
        _host.AutoRun = false;
        var viewModel = new UnregisteredVm();

        var navigationTask = _sut.NavigateToViewModelAsync(viewModel);
        Assert.False(navigationTask.IsCompleted);

        _host.RunNextPending();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => navigationTask);
        Assert.Contains(typeof(UnregisteredVm).FullName!, exception.Message);
        Assert.Null(_host.CurrentScreen);
    }

    [Fact]
    public async Task ResultOverlayShowAndCleanupMarshalThroughHost()
    {
        _host.AutoRun = false;
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var resultSource = new TaskCompletionSource<string>();
        var viewModel = new ResultVm<string> { ResultTask = resultSource.Task };

        var overlayTask = _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(viewModel);

        Assert.Equal(1, _host.PendingCount);
        Assert.Empty(_host.Overlays);
        Assert.False(overlayTask.IsCompleted);

        _host.RunNextPending();

        Assert.Single(_host.Overlays);
        Assert.Equal(1, _host.OverlayShowInsideDispatchCount);
        Assert.False(overlayTask.IsCompleted);

        resultSource.SetResult("done");
        await _host.WaitForPendingAsync(1);

        Assert.Equal(1, _host.PendingCount);
        Assert.False(overlayTask.IsCompleted);

        _host.RunNextPending();

        Assert.Empty(_host.Overlays);
        Assert.Equal("done", await overlayTask);
        Assert.True(overlayTask.IsCompletedSuccessfully);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
        Assert.Equal(0, _host.OverlayRemoveOutsideDispatchCount);
    }

    [Fact]
    public async Task ActionDialogShowAndCleanupMarshalThroughHost()
    {
        _host.AutoRun = false;
        var action = new UiAction { Title = "Ok" };

        var task = _sut.AskForActionAsync("Title", "Description", action);

        Assert.Equal(1, _host.PendingCount);
        Assert.Empty(_host.Overlays);

        _host.RunNextPending();

        Assert.Single(_host.Overlays);
        Assert.Equal(1, _host.OverlayShowInsideDispatchCount);

        _actionDialogFactory.Dialog.Complete(action);
        await _host.WaitForPendingAsync(1);

        Assert.Equal(1, _host.PendingCount);
        Assert.False(task.IsCompleted);

        _host.RunNextPending();

        Assert.Empty(_host.Overlays);
        Assert.Same(action, await task);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
        Assert.Equal(0, _host.OverlayRemoveOutsideDispatchCount);
    }

    [Fact]
    public async Task ParameterlessNavigateResolvesCachesAndShowsViewModel()
    {
        _provider.Register(() => new FirstVm());
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));

        await _sut.NavigateToViewModelAsync<FirstVm>();

        var view = Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        Assert.NotNull(view.ViewModel);
        Assert.Same(_sut, view.ViewModel.NavigationService);
        Assert.Same(view.ViewModel, _sut.GetViewModel<FirstVm>());
        Assert.True(_sut.HasViewModel<FirstVm>());
    }

    [Fact]
    public async Task ShowViewModelAliasesUseForwardNavigation()
    {
        _provider.Register(() => new FirstVm());
        _provider.Register(() => new SecondVm());
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));

        await _sut.ShowViewModelAsync<FirstVm>();
        var firstView = Assert.IsType<LifecycleTestView<FirstVm>>(_host.CurrentScreen);
        await _sut.ShowViewModelAsync(new SecondVm());

        Assert.IsType<LifecycleTestView<SecondVm>>(_host.CurrentScreen);

        await _sut.NavigateBackAsync();
        Assert.Same(firstView, _host.CurrentScreen);
    }

    [Fact]
    public async Task ShowViewModelForResultReturnsResultWhenDetachThrows()
    {
        _sut.RegisterViews(
            typeof(LifecycleTestView<ThrowingDetachResultVm>),
            typeof(ThrowingDetachResultVm));
        var resultViewModel = new ThrowingDetachResultVm();

        var result = await _sut.ShowViewModelForResultAsync<ThrowingDetachResultVm, string>(resultViewModel);

        Assert.Equal("done", result);
        Assert.Empty(_host.Overlays);
        Assert.Equal(1, resultViewModel.DetachCount);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task NavigateBackDetachesTargetWhenScreenSetFails()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        _sut.RegisterViews(typeof(LifecycleTestView<ThirdVm>), typeof(ThirdVm));
        var first = new FirstVm();
        var second = new SecondVm();
        var third = new ThirdVm();

        await _sut.NavigateToViewModelAsync(first);
        await _sut.NavigateToViewModelAsync(second);
        var secondView = _host.CurrentScreen;
        await _sut.NavigateToViewModelAsync(third);
        var thirdView = _host.CurrentScreen;
        _host.ThrowOnScreenSetFor = secondView;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.NavigateBackAsync());

        Assert.Same(thirdView, _host.CurrentScreen);
        Assert.Equal(2, second.DetachCount);
        Assert.Equal(2, third.AttachCount);

        _host.ThrowOnScreenSetFor = null;
        await _sut.NavigateBackAsync();

        Assert.Same(secondView, _host.CurrentScreen);
        Assert.Equal(3, second.AttachCount);
    }

    [Fact]
    public async Task NavigateToRootDetachesTargetWhenScreenSetFails()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        _sut.RegisterViews(typeof(LifecycleTestView<ThirdVm>), typeof(ThirdVm));
        var first = new FirstVm();
        var second = new SecondVm();
        var third = new ThirdVm();

        await _sut.NavigateToViewModelAsync(first);
        var firstView = _host.CurrentScreen;
        await _sut.NavigateToViewModelAsync(second);
        await _sut.NavigateToViewModelAsync(third);
        var thirdView = _host.CurrentScreen;
        _host.ThrowOnScreenSetFor = firstView;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.NavigateToRootAsync());

        Assert.Same(thirdView, _host.CurrentScreen);
        Assert.Equal(2, first.DetachCount);
        Assert.Equal(2, third.AttachCount);

        _host.ThrowOnScreenSetFor = null;
        await _sut.NavigateToRootAsync();

        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(3, first.AttachCount);
    }

    [Fact]
    public async Task DetachRetriesAfterFallbackDetachFailure()
    {
        _sut.RegisterViews(
            typeof(PlainTestView),
            typeof(ToggleThrowingDetachVm));
        var viewModel = new ToggleThrowingDetachVm();

        await _sut.NavigateToViewModelAsync(viewModel);
        Assert.Equal(1, viewModel.AttachCount);

        viewModel.ThrowOnDetach = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CloseAsync());
        Assert.NotNull(_host.CurrentScreen);
        Assert.Equal(1, viewModel.DetachCount);

        viewModel.ThrowOnDetach = false;
        await _sut.CloseAsync();

        Assert.Null(_host.CurrentScreen);
        Assert.Equal(2, viewModel.DetachCount);
    }

    [Fact]
    public async Task InitialPlainHostScreenIsDetachedAndReattached()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<SecondVm>), typeof(SecondVm));
        var log = new List<string>();
        var initialViewModel = new FirstVm(log);
        var initialView = new PlainTestView { ViewModel = initialViewModel };
        initialViewModel.AttachHandlers();
        _host.InitializeScreen(initialView);
        var secondViewModel = new SecondVm(log);

        await _sut.NavigateToViewModelAsync(secondViewModel);

        Assert.Equal(1, initialViewModel.DetachCount);
        Assert.Equal(["attach:first", "detach:first", "attach:second"], log);

        await _sut.NavigateBackAsync();

        Assert.Same(initialView, _host.CurrentScreen);
        Assert.Equal(2, initialViewModel.AttachCount);
        Assert.Equal(
            ["attach:first", "detach:first", "attach:second", "detach:second", "attach:first"],
            log);
    }

    [Fact]
    public async Task NavigateBackRestoresCurrentWhenTargetCleanupThrows()
    {
        _sut.RegisterViews(typeof(PlainTestView), typeof(ToggleThrowingDetachVm));
        var first = new ToggleThrowingDetachVm();
        var second = new ToggleThrowingDetachVm();
        var third = new ToggleThrowingDetachVm();

        await _sut.NavigateToViewModelAsync(first);
        await _sut.NavigateToViewModelAsync(second);
        var secondView = _host.CurrentScreen;
        await _sut.NavigateToViewModelAsync(third);
        var thirdView = _host.CurrentScreen;
        second.ThrowOnDetach = true;
        _host.ThrowOnScreenSetFor = secondView;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.NavigateBackAsync());

        Assert.Equal("Screen set failed", exception.Message);
        Assert.Same(thirdView, _host.CurrentScreen);
        Assert.Equal(2, second.AttachCount);
        Assert.Equal(2, second.DetachCount);
        Assert.Equal(1, third.DetachCount);
        Assert.Equal(2, third.AttachCount);

        second.ThrowOnDetach = false;
        _host.ThrowOnScreenSetFor = null;
        await _sut.NavigateBackAsync();

        Assert.Same(secondView, _host.CurrentScreen);
        Assert.Equal(3, second.AttachCount);
        Assert.Equal(3, second.DetachCount);
    }

    [Fact]
    public async Task NavigateToRootRestoresCurrentWhenTargetCleanupThrows()
    {
        _sut.RegisterViews(typeof(PlainTestView), typeof(ToggleThrowingDetachVm));
        var first = new ToggleThrowingDetachVm();
        var second = new ToggleThrowingDetachVm();
        var third = new ToggleThrowingDetachVm();

        await _sut.NavigateToViewModelAsync(first);
        var firstView = _host.CurrentScreen;
        await _sut.NavigateToViewModelAsync(second);
        await _sut.NavigateToViewModelAsync(third);
        var thirdView = _host.CurrentScreen;
        first.ThrowOnDetach = true;
        _host.ThrowOnScreenSetFor = firstView;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.NavigateToRootAsync());

        Assert.Equal("Screen set failed", exception.Message);
        Assert.Same(thirdView, _host.CurrentScreen);
        Assert.Equal(2, first.AttachCount);
        Assert.Equal(2, first.DetachCount);
        Assert.Equal(1, third.DetachCount);
        Assert.Equal(2, third.AttachCount);

        first.ThrowOnDetach = false;
        _host.ThrowOnScreenSetFor = null;
        await _sut.NavigateToRootAsync();

        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(3, first.AttachCount);
        Assert.Equal(3, first.DetachCount);
    }

    [Fact]
    public async Task CloseRestoresAttachmentWhenScreenClearFails()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<FirstVm>), typeof(FirstVm));
        var first = new FirstVm();
        await _sut.NavigateToViewModelAsync(first);
        var firstView = _host.CurrentScreen;
        _host.ThrowOnNullScreenSet = true;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CloseAsync());

        Assert.Equal("Screen set failed", exception.Message);
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(2, first.AttachCount);
        Assert.Equal(1, first.DetachCount);

        _host.ThrowOnNullScreenSet = false;
        await _sut.CloseAsync();

        Assert.Null(_host.CurrentScreen);
        Assert.Equal(2, first.DetachCount);
    }

    [Fact]
    public async Task CloseDoesNotInferAttachmentAfterFailedRestore()
    {
        _sut.RegisterViews(typeof(PlainTestView), typeof(ToggleThrowingDetachVm));
        var viewModel = new ToggleThrowingDetachVm();
        await _sut.NavigateToViewModelAsync(viewModel);
        Assert.Equal(1, viewModel.AttachCount);

        _host.ThrowOnNullScreenSet = true;
        viewModel.ThrowOnAttach = true;
        var exception = await Assert.ThrowsAsync<AggregateException>(() => _sut.CloseAsync());

        Assert.Equal(2, exception.InnerExceptions.Count);
        Assert.Contains("Screen set failed", exception.InnerExceptions.Select(x => x.Message));
        Assert.Contains("attach failed", exception.InnerExceptions.Select(x => x.Message));
        Assert.NotNull(_host.CurrentScreen);
        Assert.Equal(1, viewModel.DetachCount);
        Assert.Equal(2, viewModel.AttachCount);

        _host.ThrowOnNullScreenSet = false;
        viewModel.ThrowOnAttach = false;
        await _sut.CloseAsync();

        Assert.Null(_host.CurrentScreen);
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public async Task ShowViewModelForResultPreservesResultFaultWhenOverlayRemovalThrows()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var viewModel = new ResultVm<string>
        {
            ResultTask = Task.FromException<string>(new InvalidOperationException("result failed"))
        };
        _host.ThrowOnOverlayRemove = true;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(viewModel));

        Assert.Equal("result failed", exception.Message);
        Assert.Empty(_host.Overlays);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task ShowViewModelForResultPropagatesOverlayRemovalFailureOnSuccess()
    {
        _sut.RegisterViews(typeof(LifecycleTestView<ResultVm<string>>), typeof(ResultVm<string>));
        var viewModel = new ResultVm<string> { ResultTask = Task.FromResult("done") };
        _host.ThrowOnOverlayRemove = true;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ShowViewModelForResultAsync<ResultVm<string>, string>(viewModel));

        Assert.Equal("remove failed", exception.Message);
        Assert.Empty(_host.Overlays);
        Assert.Equal(1, _host.OverlayRemoveInsideDispatchCount);
    }

    [Fact]
    public async Task ForwardNavigationRestoresCurrentWhenDestinationCleanupThrows()
    {
        _sut.RegisterViews(typeof(PlainTestView), typeof(ToggleThrowingDetachVm));
        var first = new ToggleThrowingDetachVm();
        var second = new ToggleThrowingDetachVm();

        await _sut.NavigateToViewModelAsync(first);
        var firstView = _host.CurrentScreen;
        second.ThrowOnDetach = true;
        _host.ThrowOnNextScreenSet = true;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.NavigateToViewModelAsync(second));

        Assert.Equal("Screen set failed", exception.Message);
        Assert.Same(firstView, _host.CurrentScreen);
        Assert.Equal(1, first.DetachCount);
        Assert.Equal(2, first.AttachCount);
        Assert.Equal(1, second.AttachCount);
        Assert.Equal(1, second.DetachCount);
    }

    private sealed class TestServiceProvider : IServiceProvider
    {
        private readonly Dictionary<Type, Func<object?>> _factories = new();

        public void Register<T>(Func<T> factory)
        {
            _factories[typeof(T)] = () => factory();
        }

        public object? GetService(Type serviceType)
        {
            return _factories.TryGetValue(serviceType, out var factory) ? factory() : null;
        }
    }

    private sealed class FakeGumNavigationHost : IGumNavigationHost
    {
        private readonly Queue<Action> _pending = new();
        private FrameworkElement? _currentScreen;

        public bool AutoRun { get; set; } = true;
        public int InvokeCallCount { get; private set; }
        public int PendingCount => _pending.Count;
        public int ScreenSetInsideDispatchCount { get; private set; }
        public int ScreenSetOutsideDispatchCount { get; private set; }
        public int OverlayShowInsideDispatchCount { get; private set; }
        public int OverlayShowOutsideDispatchCount { get; private set; }
        public int OverlayRemoveInsideDispatchCount { get; private set; }
        public int OverlayRemoveOutsideDispatchCount { get; private set; }
        public List<FrameworkElement> Overlays { get; } = new();
        public FrameworkElement? ThrowOnScreenSetFor { get; set; }
        public bool ThrowOnNullScreenSet { get; set; }
        public bool ThrowOnNextScreenSet { get; set; }
        public bool ThrowOnOverlayRemove { get; set; }
        private bool IsExecutingAction { get; set; }

        public FrameworkElement? CurrentScreen
        {
            get => _currentScreen;
            set
            {
                if (IsExecutingAction)
                {
                    ScreenSetInsideDispatchCount++;
                }
                else
                {
                    ScreenSetOutsideDispatchCount++;
                }

                if ((value == null && ThrowOnNullScreenSet) ||
                    (ThrowOnScreenSetFor != null && ReferenceEquals(value, ThrowOnScreenSetFor)))
                {
                    throw new InvalidOperationException("Screen set failed");
                }

                if (ThrowOnNextScreenSet)
                {
                    ThrowOnNextScreenSet = false;
                    throw new InvalidOperationException("Screen set failed");
                }

                _currentScreen = value;
            }
        }

        public void InitializeScreen(FrameworkElement? screen)
        {
            _currentScreen = screen;
        }

        public void ShowOverlay(FrameworkElement content)
        {
            if (IsExecutingAction)
            {
                OverlayShowInsideDispatchCount++;
            }
            else
            {
                OverlayShowOutsideDispatchCount++;
            }

            Overlays.Add(content);
        }

        public void RemoveOverlay(FrameworkElement content)
        {
            if (IsExecutingAction)
            {
                OverlayRemoveInsideDispatchCount++;
            }
            else
            {
                OverlayRemoveOutsideDispatchCount++;
            }

            if (!Overlays.Remove(content))
            {
                throw new InvalidOperationException("Overlay was not shown");
            }

            if (ThrowOnOverlayRemove)
            {
                throw new InvalidOperationException("remove failed");
            }
        }

        public Task InvokeAsync(Action action)
        {
            InvokeCallCount++;

            if (AutoRun)
            {
                Execute(action);
                return Task.CompletedTask;
            }

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Enqueue(() =>
            {
                try
                {
                    Execute(action);
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            });
            return completion.Task;
        }

        public void RunNextPending()
        {
            if (_pending.Count == 0)
            {
                throw new InvalidOperationException("No pending action");
            }

            _pending.Dequeue()();
        }

        public async Task WaitForPendingAsync(int expectedCount)
        {
            var timeout = DateTime.UtcNow.AddSeconds(5);
            while (_pending.Count < expectedCount)
            {
                if (DateTime.UtcNow > timeout)
                {
                    throw new TimeoutException($"Timed out waiting for {expectedCount} pending actions.");
                }

                await Task.Delay(1);
            }
        }

        private void Execute(Action action)
        {
            var previous = IsExecutingAction;
            IsExecutingAction = true;
            try
            {
                action();
            }
            finally
            {
                IsExecutingAction = previous;
            }
        }
    }

    private sealed class FakeActionDialog : IGumActionDialog
    {
        private readonly TaskCompletionSource<UiAction?> _result = new();

        public FrameworkElement Content { get; } = new Panel();

        public Task<UiAction?> GetResultAsync()
        {
            return _result.Task;
        }

        public void Complete(UiAction? action)
        {
            _result.TrySetResult(action);
        }

        public void Cancel()
        {
            _result.TrySetResult(null);
        }

        public void Fail(Exception exception)
        {
            _result.TrySetException(exception);
        }
    }

    private sealed class FakeActionDialogFactory : IGumActionDialogFactory
    {
        public FakeActionDialog Dialog { get; } = new();
        public int CreateCount { get; private set; }
        public string? LastTitle { get; private set; }
        public string? LastDescription { get; private set; }
        public IReadOnlyList<UiAction>? LastActions { get; private set; }

        public IGumActionDialog Create(string title, string description, IReadOnlyList<UiAction> actions)
        {
            CreateCount++;
            LastTitle = title;
            LastDescription = description;
            LastActions = actions;
            return Dialog;
        }
    }

    private sealed class PlainTestView : Panel, IBaseView
    {
        public object? ViewModel { get; set; }
    }

    private sealed class LifecycleTestView<TViewModel> : BaseView<TViewModel>
        where TViewModel : BaseViewModel
    {
    }

    private abstract class TestViewModel : BaseViewModel
    {
        private readonly List<string>? _log;
        private readonly string _name;

        protected TestViewModel(List<string>? log, string name)
        {
            _log = log;
            _name = name;
        }

        public int AttachCount { get; private set; }
        public int DetachCount { get; private set; }

        public override void AttachHandlers()
        {
            AttachCount++;
            _log?.Add($"attach:{_name}");
        }

        public override void DetachHandlers()
        {
            DetachCount++;
            _log?.Add($"detach:{_name}");
        }
    }

    private sealed class FirstVm : TestViewModel
    {
        public FirstVm() : base(null, "first")
        {
        }

        public FirstVm(List<string> log) : base(log, "first")
        {
        }
    }

    private sealed class SecondVm : TestViewModel
    {
        public SecondVm() : base(null, "second")
        {
        }

        public SecondVm(List<string> log) : base(log, "second")
        {
        }
    }

    private sealed class ThirdVm : TestViewModel
    {
        public ThirdVm() : base(null, "third")
        {
        }

        public ThirdVm(List<string> log) : base(log, "third")
        {
        }
    }

    private sealed class UnregisteredVm : TestViewModel
    {
        public UnregisteredVm() : base(null, "unregistered")
        {
        }
    }

    private sealed class MissingProviderVm : TestViewModel
    {
        public MissingProviderVm() : base(null, "missing")
        {
        }
    }

    private sealed class ResultVm<TResult> : TestViewModel, IResultProvider<TResult>
    {
        public ResultVm() : base(null, "result")
        {
        }

        public ResultVm(List<string> log) : base(log, "result")
        {
        }

        public Task<TResult> ResultTask { get; set; } = Task.FromResult<TResult>(default!);

        public Task<TResult> GetResultAsync()
        {
            return ResultTask;
        }
    }

    private sealed class ThrowingDetachResultVm : TestViewModel, IResultProvider<string>
    {
        public ThrowingDetachResultVm() : base(null, "throwing-result")
        {
        }

        public override void DetachHandlers()
        {
            base.DetachHandlers();
            throw new InvalidOperationException("detach failed");
        }

        public Task<string> GetResultAsync()
        {
            return Task.FromResult("done");
        }
    }

    private sealed class ToggleThrowingDetachVm : TestViewModel
    {
        public ToggleThrowingDetachVm() : base(null, "toggle-throwing")
        {
        }

        public bool ThrowOnAttach { get; set; }
        public bool ThrowOnDetach { get; set; }

        public override void AttachHandlers()
        {
            base.AttachHandlers();
            if (ThrowOnAttach)
            {
                throw new InvalidOperationException("attach failed");
            }
        }

        public override void DetachHandlers()
        {
            base.DetachHandlers();
            if (ThrowOnDetach)
            {
                throw new InvalidOperationException("detach failed");
            }
        }
    }

    private sealed class UnregisteredResultVm : TestViewModel, IResultProvider<string>
    {
        public UnregisteredResultVm() : base(null, "unregistered-result")
        {
        }

        public Task<string> GetResultAsync()
        {
            return Task.FromResult("unused");
        }
    }

    private sealed class SyncDisposableVm : BaseViewModel, IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    private sealed class AsyncDisposableVm : BaseViewModel, IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class BothDisposableVm : BaseViewModel, IAsyncDisposable, IDisposable
    {
        public int DisposeCount { get; private set; }
        public int DisposeAsyncCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    private sealed class ThrowingSyncDisposableVm : BaseViewModel, IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
            throw new InvalidOperationException("Dispose failed");
        }
    }

    private sealed class ThrowingAsyncDisposableVm : BaseViewModel, IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }

        public async ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            await Task.Yield();
            throw new InvalidOperationException("DisposeAsync failed");
        }
    }

    private sealed class GatedAsyncDisposableVm : BaseViewModel, IAsyncDisposable
    {
        private readonly TaskCompletionSource _gate;

        public GatedAsyncDisposableVm(TaskCompletionSource gate)
        {
            _gate = gate;
        }

        public int DisposeAsyncCount { get; private set; }

        public async ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            await _gate.Task;
        }
    }

    private sealed class RecordingCommand : ICommand
    {
        public int ExecuteCount { get; private set; }

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
        {
            return true;
        }

        public void Execute(object? parameter)
        {
            ExecuteCount++;
        }
    }
}
