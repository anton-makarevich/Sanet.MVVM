using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Core.Services;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;

namespace Sanet.MVVM.Core.Tests.Services;

public class NavigationServiceBaseTests
{
    private readonly TestServiceProvider _provider = new();
    private readonly TestNavigationService _sut;

    public NavigationServiceBaseTests()
    {
        _sut = new TestNavigationService(_provider);
    }

    [Fact]
    public void RegisterViewsThrowsOnDuplicateRegistrationAndCreateViewAssignsViewModel()
    {
        _sut.RegisterViews(typeof(TestView), typeof(SimpleVm));
        Assert.Throws<ArgumentException>(() => _sut.RegisterViews(typeof(OtherTestView), typeof(SimpleVm)));

        var viewModel = new SimpleVm();

        var view = Assert.IsType<TestView>(_sut.CreateViewForTest(viewModel));

        Assert.Same(viewModel, view.ViewModel);
    }

    [Fact]
    public void CreateViewThrowsInvalidOperationNamingViewModelTypeWhenRegistrationIsMissing()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => _sut.CreateViewForTest(new MissingViewVm()));

        Assert.Contains(typeof(MissingViewVm).FullName!, exception.Message);
    }

    [Fact]
    public void CreateViewThrowsInvalidOperationWhenRegisteredTypeIsNotABaseView()
    {
        _sut.RegisterViews(typeof(NotAView), typeof(NotAViewVm));

        var exception = Assert.Throws<InvalidOperationException>(
            () => _sut.CreateViewForTest(new NotAViewVm()));

        Assert.Contains(typeof(NotAView).FullName!, exception.Message);
    }

    [Fact]
    public void GetViewModelCreatesCachesSetsNavigationServiceAndAvoidsDuplicateCacheEntries()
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
    public void GetViewModelAndGetNewViewModelReturnNullWhenProviderCannotResolve()
    {
        Assert.Null(_sut.GetViewModel<SyncDisposableVm>());
        Assert.Null(_sut.GetNewViewModel<SyncDisposableVm>());
        Assert.False(_sut.HasViewModel<SyncDisposableVm>());
    }

    [Fact]
    public void GetNewViewModelPrefersAsyncDisposableOverDisposable()
    {
        _provider.Register(() => new BothDisposableVm());
        var first = _sut.GetNewViewModel<BothDisposableVm>();

        var second = _sut.GetNewViewModel<BothDisposableVm>();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(1, first.DisposeAsyncCount);
        Assert.Equal(0, first.DisposeCount);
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
    public async Task GetNewViewModelAsyncReplacesViewModelCachedWhileDisposalIsPending()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _provider.Register(() => new GatedAsyncDisposableVm(gate));
        var first = await _sut.GetNewViewModelAsync<GatedAsyncDisposableVm>();
        Assert.NotNull(first);

        var refreshTask = _sut.GetNewViewModelAsync<GatedAsyncDisposableVm>();
        await Task.Delay(50);
        var raced = _sut.GetViewModel<GatedAsyncDisposableVm>();
        Assert.NotNull(raced);
        Assert.NotSame(first, raced);
        Assert.False(refreshTask.IsCompleted);

        gate.SetResult();
        var refreshed = await refreshTask;

        Assert.NotNull(refreshed);
        Assert.NotSame(first, refreshed);
        Assert.NotSame(raced, refreshed);
        Assert.Equal(1, raced.DisposeAsyncCount);
        Assert.Same(refreshed, _sut.GetViewModel<GatedAsyncDisposableVm>());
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
    }

    [Fact]
    public async Task ParameterlessNavigationAndShowAliasesResolveAndDelegateViewModel()
    {
        _provider.Register(() => new ResultVm<SimpleVm> { ResultTask = Task.FromResult(new SimpleVm()) });
        _provider.Register(() => new SimpleVm());

        await _sut.NavigateToViewModelAsync<SimpleVm>();

        var simpleViewModel = _sut.GetViewModel<SimpleVm>();
        Assert.NotNull(simpleViewModel);
        Assert.Same(simpleViewModel, _sut.LastNavigatedViewModel);
        Assert.Same(_sut, simpleViewModel.NavigationService);

        await _sut.ShowViewModelAsync<SimpleVm>();
        Assert.Same(simpleViewModel, _sut.LastNavigatedViewModel);

        await _sut.ShowViewModelForResultAsync<ResultVm<SimpleVm>, SimpleVm>();

        Assert.Same(_sut.GetViewModel<ResultVm<SimpleVm>>(), _sut.LastResultViewModel);
        Assert.Same(_sut, _sut.LastResultViewModel!.NavigationService);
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

    private sealed class TestNavigationService(IServiceProvider services) : NavigationServiceBase(services)
    {
        public BaseViewModel? LastNavigatedViewModel { get; private set; }
        public BaseViewModel? LastResultViewModel { get; private set; }

        public IBaseView CreateViewForTest(BaseViewModel viewModel)
        {
            return CreateView(viewModel);
        }

        public override Task NavigateToViewModelAsync<T>(T viewModel)
        {
            LastNavigatedViewModel = viewModel;
            return Task.CompletedTask;
        }

        public override Task<TResult> ShowViewModelForResultAsync<T, TResult>(T viewModel)
        {
            LastResultViewModel = viewModel;
            return Task.FromResult(default(TResult)!);
        }

        public override Task NavigateBackAsync() => Task.CompletedTask;

        public override Task CloseAsync() => Task.CompletedTask;

        public override Task NavigateToRootAsync() => Task.CompletedTask;

        public override Task<UiAction?> AskForActionAsync(string title, string description, params UiAction[] actions)
        {
            return Task.FromResult<UiAction?>(null);
        }
    }

    private sealed class TestView : IBaseView
    {
        public object? ViewModel { get; set; }
    }

    private sealed class OtherTestView : IBaseView
    {
        public object? ViewModel { get; set; }
    }

    private sealed class NotAView
    {
    }

    private sealed class SimpleVm : BaseViewModel
    {
    }

    private sealed class MissingViewVm : BaseViewModel
    {
    }

    private sealed class NotAViewVm : BaseViewModel
    {
    }

    private sealed class ResultVm<TResult> : BaseViewModel, IResultProvider<TResult>
    {
        public Task<TResult> ResultTask { get; set; } = Task.FromResult<TResult>(default!);

        public Task<TResult> GetResultAsync()
        {
            return ResultTask;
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

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return new ValueTask(Task.FromException(new InvalidOperationException("DisposeAsync failed")));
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
}
