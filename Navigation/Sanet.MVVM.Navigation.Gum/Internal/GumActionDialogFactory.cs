using Sanet.MVVM.Core.Models;
using Sanet.MVVM.Navigation.Gum.Views;

namespace Sanet.MVVM.Navigation.Gum.Internal;

internal sealed class GumActionDialogFactory : IGumActionDialogFactory
{
    public IGumActionDialog Create(string title, string description, IReadOnlyList<UiAction> actions)
    {
        return new GumActionDialog(title, description, actions);
    }
}
