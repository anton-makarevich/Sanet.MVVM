# Sanet.MVVM.Views.Gum

Typed Gum Forms base view that connects a view model to a `Gum.Forms.Controls.Panel`.

## Installation

```bash
dotnet add package Sanet.MVVM.Views.Gum
```

## Minimal usage

```csharp
using Gum.Forms.Controls;
using Sanet.MVVM.Views.Gum;

public sealed class MainView : BaseView<MainViewModel>
{
    private readonly Label _title = new();

    public MainView()
    {
        AddChild(_title);
        _title.SetBinding(nameof(Label.Text), nameof(MainViewModel.Title));
    }

    protected override void OnViewModelSet()
    {
        // Called after ViewModel and BindingContext are assigned.
    }
}
```

`BaseView<TViewModel>` assigns the view model to Gum's `BindingContext`, so descendant Gum controls
can use `SetBinding` and inherit the context.

## Lifecycle contract

Gum Forms does not expose reliable visual-tree attached or detached events, so lifecycle is explicit:

```csharp
var view = new MainView
{
    ViewModel = viewModel
};

view.Attach();   // calls viewModel.AttachHandlers()

view.Detach();   // calls viewModel.DetachHandlers()
```

- `BaseView<TViewModel>` derives from `Gum.Forms.Controls.Panel` and implements
  `IBaseView<TViewModel>` and `IGumViewLifecycle`.
- Setting `ViewModel` stores the value, assigns it to `BindingContext`, and then calls the virtual
  `OnViewModelSet()` hook.
- Clearing `ViewModel` sets `BindingContext` to `null` and detaches the previous view model's
  handlers when the view is attached.
- Replacing `ViewModel` while attached detaches the old view model's handlers before attaching the
  new view model's handlers.
- `Attach()` and `Detach()` are idempotent and call `AttachHandlers()`/`DetachHandlers()` at most
  once per attachment. Handlers are never called from the constructor.
- The explicit `IBaseView.ViewModel` implementation forwards to the typed `ViewModel` property.
- A navigation service or host is responsible for calling `Attach()` when a view is shown and
  `Detach()` when it is hidden. This package does not include navigation or host bootstrap code.

## Notes and limitations

- Views used for navigation need a public parameterless constructor because navigation creates
  them with `Activator.CreateInstance`.
- The package is renderer-neutral and host-neutral. It references only `Sanet.MVVM.Core` and
  `FlatRedBall.GumCommon`; the host is still responsible for initializing Gum and its renderer.
- Gum navigation is provided by the separate `Sanet.MVVM.Navigation.Gum` package
  (`GumNavigationService` and `IGumNavigationHost`). This package does not initialize Gum or provide
  navigation by itself.

## Links

- [Repository README](https://github.com/anton-makarevich/Sanet.MVVM/blob/main/README.md)

## License

MIT. See [LICENSE](https://github.com/anton-makarevich/Sanet.MVVM/blob/main/LICENSE).
