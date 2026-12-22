using Sanet.MVVM.Core.Models;

namespace Sanet.MVVM.Navigation.Gum.Internal;

internal interface IGumActionDialogFactory
{
    IGumActionDialog Create(string title, string description, IReadOnlyList<UiAction> actions);
}
