# Sanet.MVVM.Navigation.Gum

Gum Forms implementation of `INavigationService` for Gum/MonoGame and future Gum hosts.

## Installation

```bash
dotnet add package Sanet.MVVM.Navigation.Gum
```

## Minimal host implementation

Gum has no application lifetime, `TopLevel`, overlay layer, or UI dispatcher contract, so the
renderer/game project supplies an `IGumNavigationHost`. It owns the root container, the current
screen, modal overlay presentation (including a dimmed hit-test-blocking backdrop), and marshalling
to the Gum/game-loop thread.

```csharp
using System.Collections.Concurrent;
using Gum.Forms.Controls;
using Sanet.MVVM.Navigation.Gum;

public sealed class MyGumHost : IGumNavigationHost
{
    private readonly Panel _root;
    private readonly ConcurrentQueue<(Action Action, TaskCompletionSource Completion)> _pending = new();
    private readonly Dictionary<FrameworkElement, FrameworkElement> _overlayBackdrops = new();
    private FrameworkElement? _currentScreen;

    public MyGumHost(Panel root)
    {
        _root = root;
    }

    public FrameworkElement? CurrentScreen
    {
        get => _currentScreen;
        set
        {
            if (_currentScreen != null)
            {
                _root.RemoveChild(_currentScreen);
            }

            _currentScreen = value;

            if (_currentScreen != null)
            {
                _root.AddChild(_currentScreen);
            }
        }
    }

    public void ShowOverlay(FrameworkElement content)
    {
        // Style the backdrop as a dimmed, hit-test-blocking panel for your Gum theme.
        var backdrop = new Panel();
        try
        {
            _root.AddChild(backdrop);
            _root.AddChild(content);
        }
        catch
        {
            _root.RemoveChild(content);
            _root.RemoveChild(backdrop);
            throw;
        }

        _overlayBackdrops[content] = backdrop;
    }

    public void RemoveOverlay(FrameworkElement content)
    {
        if (_overlayBackdrops.Remove(content, out var backdrop))
        {
            _root.RemoveChild(backdrop);
        }

        _root.RemoveChild(content);
    }

    public Task InvokeAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending.Enqueue((action, completion));
        return completion.Task;
    }

    // Call this from the game loop's Update so queued UI work runs on the Gum thread.
    public void ProcessPendingActions()
    {
        while (_pending.TryDequeue(out var operation))
        {
            try
            {
                operation.Action();
                operation.Completion.SetResult();
            }
            catch (Exception exception)
            {
                operation.Completion.SetException(exception);
            }
        }
    }
}
```

Host implementation expectations:

- `CurrentScreen`, `ShowOverlay`, and `RemoveOverlay` must be called only from the Gum/game-loop
  thread. The navigation service invokes them inside a callback passed to `InvokeAsync`.
- `InvokeAsync` must marshal `action` to the Gum/game-loop thread and return a task that completes
  after `action` has run. Do not assume `SynchronizationContext.Current` is set.
- `ShowOverlay` must place the supplied content above the current screen with a modal backdrop
  that blocks input to the screen underneath. If it throws, it must roll back any partially added
  content or backdrop before propagating the exception.
- `RemoveOverlay` must remove the earlier supplied content and its backdrop. If it throws, the host
  must still complete the cleanup (or otherwise leave no overlay or input-blocking backdrop behind);
  the navigation service does not retry removal.
- A host may start with no current screen or with an initial `IBaseView` already shown. If an
  initial screen is present, the navigation service pushes it onto the back stack when navigating
  forward. The host owns attaching the initial screen before handing it over: call `Attach()` for
  `IGumViewLifecycle` views, or `AttachHandlers()` on the view model for plain `IBaseView`
  implementations. The navigation service owns detaching and reattaching it after that.

## Minimal usage

```csharp
using Sanet.MVVM.Navigation.Gum;

var navigation = new GumNavigationService(serviceProvider, gumHost);

navigation.RegisterViews(typeof(MainView), typeof(MainViewModel));
navigation.RegisterViews(typeof(DetailsView), typeof(DetailsViewModel));

await navigation.NavigateToViewModelAsync<MainViewModel>();
```

- `RegisterViews(viewType, viewModelType)` takes the view type first. Register each pair once;
  duplicate registrations throw.
- Views must implement `IBaseView` and derive from Gum's `FrameworkElement` (for example
  `BaseView<TViewModel>` from `Sanet.MVVM.Views.Gum`) and have a public parameterless constructor.
- View models must be resolvable from the supplied `IServiceProvider` for the parameterless
  navigation overloads.
- `BaseView<TViewModel>` implements `IGumViewLifecycle`; the navigation service calls `Attach()`
  when a view is shown and `Detach()` when it is hidden. For plain `IBaseView` implementations that
  do not implement `IGumViewLifecycle`, the service calls `AttachHandlers()`/`DetachHandlers()` on
  the view model directly and tracks the attachment to avoid double calls.

## Behavior

- `NavigateToViewModelAsync(viewModel)` / `ShowViewModelAsync(viewModel)` and the parameterless
  overloads push the current view onto the back stack and replace the host's current screen.
- `NavigateBackAsync()` detaches the current view, pops and restores the previous view, and attaches
  it. It is a no-op when the back stack is empty.
- `NavigateToRootAsync()` detaches the current view, restores the bottom view of the back stack,
  and clears the back stack. It is a no-op when the back stack is empty.
- `ShowViewModelForResultAsync<T, TResult>(viewModel)` creates the registered view, assigns the
  view model and navigation service, attaches handlers, and shows the view through the host's
  modal overlay (without touching the screen back stack). It awaits
  `IResultProvider<TResult>.GetResultAsync()` and always detaches and removes the overlay in a
  `finally` block, including on completion, exception, or cancellation. Result providers must
  complete their own result task directly; calling the inherited `BaseViewModel.CloseAsync(result)`
  from an overlay calls `INavigationService.CloseAsync()`, which clears the underlying current
  screen rather than dismissing the overlay.
- `AskForActionAsync(title, description, actions)` shows a Gum Forms modal dialog overlay with the
  supplied title, description, and one button per `UiAction.Title`. It returns the selected
  `UiAction`, or `null` when the dialog is canceled (for example with Escape) or closed. It does not
  execute `UiAction.Command`; the caller decides what to do. No view registration is required. Gum
  must already be initialized so the dialog's `Label`/`Button` controls can create their visuals.
- All navigation, result-overlay, and action-dialog UI work is marshalled through
  `IGumNavigationHost.InvokeAsync`, and the returned task completes after the host has applied the
  UI change.
- `GetViewModel<T>()` and `HasViewModel<T>()` inspect the view-model cache; `GetViewModel<T>()`
  resolves and caches a new view model when one is not cached. `GetNewViewModel<T>()` and
  `GetNewViewModelAsync<T>()` remove any cached view model of the requested type, dispose it
  (preferring `IAsyncDisposable`, then `IDisposable`, and swallowing teardown failures), and create
  a fresh one. If another caller caches an instance of the same type while async disposal is
  pending, `GetNewViewModelAsync<T>()` returns that cached instance instead of creating another.

## `CloseAsync()` semantics

Unlike `Sanet.MVVM.Navigation.Avalonia` (which throws `NotImplementedException`), `CloseAsync()`
clears the current screen: it detaches the current view/view model handlers and sets
`IGumNavigationHost.CurrentScreen` to `null`. It does **not** pop or restore views from the back
stack; use `NavigateBackAsync()` for stack-based back navigation. When there is no current screen,
`CloseAsync()` completes as a no-op without throwing. The back stack is left untouched, so a later
`NavigateBackAsync()` can still restore a previously pushed view.

`CloseAsync()` has no notion of the calling view or view model: it clears whichever screen is
current when the callback runs, so a deferred close can clear a successor screen. In particular,
calling the inherited `BaseViewModel.CloseAsync(result)` from a result-overlay view model invokes
`CloseAsync()` on the underlying current screen before raising `OnResult`; result-overlay providers
must complete their own result task directly instead. If clearing the screen fails and reattaching
the detached current screen also fails, `CloseAsync()` faults with an `AggregateException`
containing both failures and leaves recovery of the visible screen to the host.

## Notes and limitations

- This package references only `Sanet.MVVM.Core`, `FlatRedBall.GumCommon`, and
  `Sanet.MVVM.Views.Gum`. It does not reference MonoGame or Avalonia and does not initialize Gum or
  its renderer.
- The action dialog is constructed with Gum Forms controls and is only expected to run after the
  host has initialized Gum and its default Forms visuals.
- Register each view/view-model mapping once; `RegisterViews` uses a dictionary `Add` and duplicate
  registrations throw.

## Links

- [Repository README](https://github.com/anton-makarevich/Sanet.MVVM/blob/main/README.md)

## License

MIT. See [LICENSE](https://github.com/anton-makarevich/Sanet.MVVM/blob/main/LICENSE).
