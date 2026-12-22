using Gum.Forms.Controls;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;

namespace Sanet.MVVM.Views.Gum;

/// <summary>
/// Typed Gum Forms base view that connects a view model to a <see cref="Panel"/>.
/// </summary>
/// <typeparam name="TViewModel">The type of view model hosted by the view.</typeparam>
/// <remarks>
/// Derived views should provide a public parameterless constructor so navigation can create them
/// with <see cref="Activator.CreateInstance(Type)"/>. Add child controls to the view itself,
/// which is a Gum Forms <see cref="Panel"/>.
/// </remarks>
public abstract class BaseView<TViewModel> : Panel, IBaseView<TViewModel>, IGumViewLifecycle
    where TViewModel : BaseViewModel
{
    private bool _isAttached;
    private TViewModel? _attachedViewModel;

    /// <summary>
    /// Gets or sets the view model hosted by this view.
    /// </summary>
    /// <remarks>
    /// Assigning a view model stores it, sets Gum <see cref="FrameworkElement.BindingContext"/>
    /// to the same instance, and then calls <see cref="OnViewModelSet"/>. If the view is attached,
    /// the previous view model's handlers are detached and the new view model's handlers are
    /// attached.
    /// </remarks>
    public virtual TViewModel? ViewModel
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                BindingContext = value;
                RunOnViewModelSet();
                return;
            }

            DetachAttachedViewModel();

            field = value;
            BindingContext = value;
            RunOnViewModelSet();
        }
    }

    object? IBaseView.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (TViewModel?)value;
    }

    /// <summary>
    /// Attaches the current view model's handlers. Repeated calls are ignored while the view is
    /// already attached.
    /// </summary>
    public void Attach()
    {
        if (_isAttached)
        {
            AttachCurrentViewModel();
            return;
        }

        _isAttached = true;
        try
        {
            AttachCurrentViewModel();
        }
        catch
        {
            _isAttached = false;
            throw;
        }
    }

    /// <summary>
    /// Detaches the current view model's handlers. Repeated calls are ignored while the view is
    /// already detached.
    /// </summary>
    public void Detach()
    {
        if (!_isAttached)
        {
            return;
        }

        _isAttached = false;
        try
        {
            DetachAttachedViewModel();
        }
        catch
        {
            _isAttached = true;
            throw;
        }
    }

    /// <summary>
    /// Called after <see cref="ViewModel"/> and Gum <see cref="FrameworkElement.BindingContext"/>
    /// have been updated.
    /// </summary>
    protected virtual void OnViewModelSet()
    {
    }

    private void RunOnViewModelSet()
    {
        try
        {
            OnViewModelSet();
        }
        finally
        {
            AttachCurrentViewModel();
        }
    }

    private void AttachCurrentViewModel()
    {
        if (!_isAttached)
        {
            return;
        }

        var viewModel = ViewModel;
        if (viewModel == null || ReferenceEquals(_attachedViewModel, viewModel))
        {
            return;
        }

        _attachedViewModel = viewModel;
        try
        {
            viewModel.AttachHandlers();
        }
        catch
        {
            if (ReferenceEquals(_attachedViewModel, viewModel))
            {
                _attachedViewModel = null;
            }

            throw;
        }
    }

    private void DetachAttachedViewModel()
    {
        var viewModel = _attachedViewModel;
        if (viewModel == null)
        {
            return;
        }

        viewModel.DetachHandlers();
        if (ReferenceEquals(_attachedViewModel, viewModel))
        {
            _attachedViewModel = null;
        }
    }
}
