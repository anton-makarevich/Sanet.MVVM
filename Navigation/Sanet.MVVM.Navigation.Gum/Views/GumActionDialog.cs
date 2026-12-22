using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.Input;
using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Navigation.Gum.Internal;

namespace Sanet.MVVM.Navigation.Gum.Views;

internal sealed class GumActionDialog : Panel, IGumActionDialog
{
    private readonly TaskCompletionSource<UiAction?> _resultSource =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public GumActionDialog(string title, string description, IReadOnlyList<UiAction> actions)
    {
        Width = 100;
        WidthUnits = DimensionUnitType.PercentageOfParent;
        Height = 100;
        HeightUnits = DimensionUnitType.PercentageOfParent;

        var layout = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 8,
            Width = 420,
            HeightUnits = DimensionUnitType.RelativeToChildren
        };
        layout.Anchor(global::Gum.Wireframe.Anchor.Center);

        AddChild(layout);

        layout.AddChild(new Label { Text = title });
        layout.AddChild(new Label { Text = description });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        layout.AddChild(buttons);

        foreach (var action in actions)
        {
            var selectedAction = action;
            var button = new Button { Text = selectedAction.Title };
            button.Click += (_, _) => _resultSource.TrySetResult(selectedAction);
            button.KeyDown += HandleKeyDown;
            buttons.AddChild(button);
        }

        KeyDown += HandleKeyDown;
    }

    public FrameworkElement Content => this;

    public Task<UiAction?> GetResultAsync()
    {
        return _resultSource.Task;
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Keys.Escape)
        {
            _resultSource.TrySetResult(null);
        }
    }
}
