using Gum.Forms.Controls;
using Sanet.MVVM.Core.ViewModels;
using Sanet.MVVM.Core.Views;
using Sanet.MVVM.Views.Gum;

namespace Sanet.MVVM.Views.Gum.Tests;

public class BaseViewTests
{
    [Fact]
    public void DerivedViewCanBeCreatedWithParameterlessConstructor()
    {
        var view = Activator.CreateInstance(typeof(TestView));

        var baseView = Assert.IsAssignableFrom<BaseView<TestViewModel>>(view);
        Assert.IsAssignableFrom<Panel>(baseView);
        Assert.IsAssignableFrom<IBaseView>(baseView);
        Assert.IsAssignableFrom<IBaseView<TestViewModel>>(baseView);
        Assert.IsAssignableFrom<IGumViewLifecycle>(baseView);
        Assert.Null(baseView.ViewModel);
        Assert.Null(baseView.BindingContext);
    }

    [Fact]
    public void ConstructorDoesNotCallHandlersEvenWhenDerivedViewAssignsViewModel()
    {
        var viewModel = new TestViewModel();

        var view = new ViewSettingViewModelInConstructor(viewModel);

        Assert.Same(viewModel, view.ViewModel);
        Assert.Same(viewModel, view.BindingContext);
        Assert.Equal(0, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public void SettingViewModelStoresValueAssignsBindingContextAndCallsOnViewModelSet()
    {
        var viewModel = new TestViewModel();
        var view = new TestView();

        view.ViewModel = viewModel;

        Assert.Same(viewModel, view.ViewModel);
        Assert.Same(viewModel, view.BindingContext);
        Assert.Equal(1, view.OnViewModelSetCount);
        Assert.Equal(0, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public void OnViewModelSetIsCalledAfterBindingContextIsAssigned()
    {
        var viewModel = new TestViewModel();
        var view = new TestView();

        view.ViewModel = viewModel;

        var assignedContext = Assert.Single(view.BindingContextSeenInOnViewModelSet);
        Assert.Same(viewModel, assignedContext);
    }

    [Fact]
    public void BindingContextIsInheritedByChildControls()
    {
        var viewModel = new TestViewModel();
        var view = new TestView();
        var child = new Panel();

        view.AddChild(child);
        view.ViewModel = viewModel;

        Assert.Same(viewModel, child.BindingContext);
    }

    [Fact]
    public void AttachCallsAttachHandlersOnceAndIsIdempotent()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };

        view.Attach();
        view.Attach();
        view.Attach();

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public void AttachWithoutViewModelIsSafeAndAttachesWhenViewModelIsLaterSet()
    {
        var viewModel = new TestViewModel();
        var view = new TestView();

        view.Attach();
        view.Attach();
        view.ViewModel = viewModel;

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public void AttachCanBeInvokedThroughLifecycleInterface()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };
        IGumViewLifecycle lifecycle = view;

        lifecycle.Attach();
        lifecycle.Attach();

        Assert.Equal(1, viewModel.AttachCount);
    }

    [Fact]
    public void DetachCallsDetachHandlersOnceAndIsIdempotent()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };

        view.Attach();
        view.Detach();
        view.Detach();
        view.Detach();

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void DetachWithoutAttachDoesNotCallHandlers()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };

        view.Detach();

        Assert.Equal(0, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
    }

    [Fact]
    public void DetachCanBeInvokedThroughLifecycleInterface()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };
        IGumViewLifecycle lifecycle = view;

        lifecycle.Attach();
        lifecycle.Detach();
        lifecycle.Detach();

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void ReplacingViewModelWhileAttachedDetachesOldAndAttachesNew()
    {
        var oldViewModel = new TestViewModel();
        var newViewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = oldViewModel
        };
        view.Attach();

        view.ViewModel = newViewModel;

        Assert.Equal(1, oldViewModel.AttachCount);
        Assert.Equal(1, oldViewModel.DetachCount);
        Assert.Equal(1, newViewModel.AttachCount);
        Assert.Equal(0, newViewModel.DetachCount);
        Assert.Same(newViewModel, view.ViewModel);
        Assert.Same(newViewModel, view.BindingContext);
        Assert.Equal(2, view.OnViewModelSetCount);
        Assert.Same(newViewModel, view.BindingContextSeenInOnViewModelSet[1]);
    }

    [Fact]
    public void ReplacingViewModelWhileDetachedDoesNotCallHandlers()
    {
        var oldViewModel = new TestViewModel();
        var newViewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = oldViewModel
        };

        view.ViewModel = newViewModel;

        Assert.Equal(0, oldViewModel.AttachCount);
        Assert.Equal(0, oldViewModel.DetachCount);
        Assert.Equal(0, newViewModel.AttachCount);
        Assert.Equal(0, newViewModel.DetachCount);
        Assert.Same(newViewModel, view.ViewModel);
        Assert.Same(newViewModel, view.BindingContext);
    }

    [Fact]
    public void AssigningSameViewModelWhileAttachedDoesNotCallHandlersAgain()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };
        view.Attach();

        view.ViewModel = viewModel;

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
        Assert.Equal(2, view.OnViewModelSetCount);
    }

    [Fact]
    public void ClearingViewModelWhileAttachedDetachesCurrentViewModelAndClearsContext()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };
        view.Attach();

        view.ViewModel = null;

        Assert.Null(view.ViewModel);
        Assert.Null(view.BindingContext);
        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(1, viewModel.DetachCount);
        Assert.Equal(2, view.OnViewModelSetCount);
        Assert.Null(view.BindingContextSeenInOnViewModelSet[1]);

        view.Detach();
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void ClearingViewModelWhileDetachedUpdatesContextWithoutCallingHandlers()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };

        view.ViewModel = null;

        Assert.Null(view.ViewModel);
        Assert.Null(view.BindingContext);
        Assert.Equal(0, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);
        Assert.Equal(2, view.OnViewModelSetCount);
    }

    [Fact]
    public void NonGenericIBaseViewModelBehavesLikeTypedViewModel()
    {
        var typedViewModel = new TestViewModel();
        var typedView = new TestView();
        var nonGenericView = new TestView();
        IBaseView nonGeneric = nonGenericView;

        typedView.ViewModel = typedViewModel;
        nonGeneric.ViewModel = typedViewModel;

        Assert.Same(typedView.ViewModel, nonGenericView.ViewModel);
        Assert.Same(typedView.ViewModel, nonGeneric.ViewModel);
        Assert.Same(typedView.BindingContext, nonGenericView.BindingContext);
        Assert.Equal(typedView.OnViewModelSetCount, nonGenericView.OnViewModelSetCount);

        var replacement = new TestViewModel();
        typedView.ViewModel = replacement;
        nonGeneric.ViewModel = replacement;

        Assert.Same(replacement, nonGenericView.ViewModel);
        Assert.Same(replacement, nonGeneric.ViewModel);
        Assert.Same(replacement, nonGenericView.BindingContext);

        typedView.ViewModel = null;
        nonGeneric.ViewModel = null;

        Assert.Null(typedView.ViewModel);
        Assert.Null(nonGenericView.ViewModel);
        Assert.Null(nonGeneric.ViewModel);
        Assert.Null(nonGenericView.BindingContext);
    }

    [Fact]
    public void NonGenericIBaseViewModelDrivesAttachedLifecycle()
    {
        var oldViewModel = new TestViewModel();
        var newViewModel = new TestViewModel();
        var view = new TestView();
        IBaseView nonGeneric = view;

        nonGeneric.ViewModel = oldViewModel;
        view.Attach();
        nonGeneric.ViewModel = newViewModel;

        Assert.Equal(1, oldViewModel.AttachCount);
        Assert.Equal(1, oldViewModel.DetachCount);
        Assert.Equal(1, newViewModel.AttachCount);

        nonGeneric.ViewModel = null;

        Assert.Equal(1, newViewModel.DetachCount);
        Assert.Null(view.BindingContext);
    }

    [Fact]
    public void OnViewModelSetCallingAttachDoesNotAttachHandlersTwice()
    {
        var viewModel = new TestViewModel();
        var view = new AttachInOnViewModelSetView
        {
            ViewModel = viewModel
        };

        Assert.Equal(1, viewModel.AttachCount);
        Assert.Equal(0, viewModel.DetachCount);

        view.Detach();

        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void ReentrantViewModelReplacementInOnViewModelSetAttachesOnlyLatestViewModel()
    {
        var initialViewModel = new TestViewModel();
        var intermediateViewModel = new TestViewModel();
        var finalViewModel = new TestViewModel();
        var view = new ReplacingViewModelInOnViewModelSetView
        {
            ViewModel = initialViewModel
        };
        view.Attach();
        view.Replacement = finalViewModel;

        view.ViewModel = intermediateViewModel;

        Assert.Equal(1, initialViewModel.AttachCount);
        Assert.Equal(1, initialViewModel.DetachCount);
        Assert.Equal(0, intermediateViewModel.AttachCount);
        Assert.Equal(0, intermediateViewModel.DetachCount);
        Assert.Equal(1, finalViewModel.AttachCount);
        Assert.Equal(0, finalViewModel.DetachCount);
        Assert.Same(finalViewModel, view.ViewModel);
        Assert.Same(finalViewModel, view.BindingContext);

        view.Detach();

        Assert.Equal(1, finalViewModel.DetachCount);
    }

    [Fact]
    public void AttachHandlersFailureRestoresAttachmentStateSoAttachCanBeRetried()
    {
        var viewModel = new TestViewModel
        {
            ThrowOnAttach = true
        };
        var view = new TestView
        {
            ViewModel = viewModel
        };

        Assert.Throws<InvalidOperationException>(() => view.Attach());
        Assert.Equal(1, viewModel.AttachAttempts);
        Assert.Equal(0, viewModel.AttachCount);

        viewModel.ThrowOnAttach = false;
        view.Attach();
        view.Attach();

        Assert.Equal(2, viewModel.AttachAttempts);
        Assert.Equal(1, viewModel.AttachCount);

        view.Detach();
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void DetachHandlersFailureRestoresAttachmentStateSoDetachCanBeRetried()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = viewModel
        };
        view.Attach();
        viewModel.ThrowOnDetach = true;

        Assert.Throws<InvalidOperationException>(() => view.Detach());
        Assert.Equal(1, viewModel.DetachAttempts);
        Assert.Equal(0, viewModel.DetachCount);

        view.Attach();
        Assert.Equal(1, viewModel.AttachCount);

        viewModel.ThrowOnDetach = false;
        view.Detach();
        view.Detach();

        Assert.Equal(2, viewModel.DetachAttempts);
        Assert.Equal(1, viewModel.DetachCount);
    }

    [Fact]
    public void OnViewModelSetFailureWhileAttachedKeepsNewViewModelAttachedAndRecoverable()
    {
        var oldViewModel = new TestViewModel();
        var newViewModel = new TestViewModel();
        var view = new TestView
        {
            ViewModel = oldViewModel
        };
        view.Attach();
        view.ThrowOnNextViewModelSet = true;

        Assert.Throws<InvalidOperationException>(() => view.ViewModel = newViewModel);

        Assert.Same(newViewModel, view.ViewModel);
        Assert.Same(newViewModel, view.BindingContext);
        Assert.Equal(1, oldViewModel.DetachCount);
        Assert.Equal(1, newViewModel.AttachCount);

        view.ViewModel = newViewModel;

        Assert.Equal(1, newViewModel.AttachCount);
        Assert.Equal(0, newViewModel.DetachCount);

        view.Detach();

        Assert.Equal(1, newViewModel.DetachCount);
    }

    [Fact]
    public void OnViewModelSetFailureWhileDetachedKeepsViewModelReachableForAttach()
    {
        var viewModel = new TestViewModel();
        var view = new TestView
        {
            ThrowOnNextViewModelSet = true
        };

        Assert.Throws<InvalidOperationException>(() => view.ViewModel = viewModel);

        Assert.Same(viewModel, view.ViewModel);
        Assert.Equal(0, viewModel.AttachCount);

        view.Attach();

        Assert.Equal(1, viewModel.AttachCount);
    }

    private class TestView : BaseView<TestViewModel>
    {
        public int OnViewModelSetCount { get; private set; }

        public bool ThrowOnNextViewModelSet { get; set; }

        public List<object?> BindingContextSeenInOnViewModelSet { get; } = new();

        protected override void OnViewModelSet()
        {
            OnViewModelSetCount++;
            BindingContextSeenInOnViewModelSet.Add(BindingContext);
            if (ThrowOnNextViewModelSet)
            {
                ThrowOnNextViewModelSet = false;
                throw new InvalidOperationException("OnViewModelSet failed");
            }
        }
    }

    private sealed class AttachInOnViewModelSetView : BaseView<TestViewModel>
    {
        protected override void OnViewModelSet()
        {
            Attach();
        }
    }

    private sealed class ReplacingViewModelInOnViewModelSetView : BaseView<TestViewModel>
    {
        public TestViewModel? Replacement { get; set; }

        protected override void OnViewModelSet()
        {
            if (Replacement != null && !ReferenceEquals(ViewModel, Replacement))
            {
                ViewModel = Replacement;
            }
        }
    }

    private sealed class ViewSettingViewModelInConstructor : BaseView<TestViewModel>
    {
        public ViewSettingViewModelInConstructor(TestViewModel viewModel)
        {
            ViewModel = viewModel;
        }
    }

    private sealed class TestViewModel : BaseViewModel
    {
        public int AttachCount { get; private set; }

        public int DetachCount { get; private set; }

        public int AttachAttempts { get; private set; }

        public int DetachAttempts { get; private set; }

        public bool ThrowOnAttach { get; set; }

        public bool ThrowOnDetach { get; set; }

        public override void AttachHandlers()
        {
            AttachAttempts++;
            if (ThrowOnAttach)
            {
                throw new InvalidOperationException("AttachHandlers failed");
            }

            AttachCount++;
        }

        public override void DetachHandlers()
        {
            DetachAttempts++;
            if (ThrowOnDetach)
            {
                throw new InvalidOperationException("DetachHandlers failed");
            }

            DetachCount++;
        }
    }
}
