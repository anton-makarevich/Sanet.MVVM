using Gum.Forms.Controls;
using Sanet.MVVM.Core.Models;

namespace Sanet.MVVM.Navigation.Gum.Internal;

internal interface IGumActionDialog
{
    FrameworkElement Content { get; }

    Task<UiAction?> GetResultAsync();
}
