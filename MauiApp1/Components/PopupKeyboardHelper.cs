using CommunityToolkit.Maui.Views;

#if ANDROID
using Android.Views;
using AndroidX.Core.View;
#elif IOS
using CoreGraphics;
using Foundation;
using UIKit;
#endif

namespace MauiApp1.Components;

/// <summary>
/// Pomocnik dostosowujący położenie i maksymalną wysokość okien <see cref="Popup"/> po wysunięciu klawiatury ekranowej na Androidzie i iOS.
/// Chroni pola tekstowe, przyciski akcji i listy przed zasłonięciem przez klawiaturę bez podwójnego przesuwania układu.
/// </summary>
public static class PopupKeyboardHelper
{
    /// <summary>
    /// Podpina obserwację klawiatury ekranowej do przekazanego okna dialogowego oraz opcjonalnego kontenera <see cref="ScrollView"/>.
    /// Automatycznie sprząta subskrypcje podczas zamykania okna lub odpinania jego handlera.
    /// </summary>
    /// <param name="popup">Okno <see cref="Popup"/>, którego marginesy i wysokość mają reagować na klawiaturę.</param>
    /// <param name="scrollView">Opcjonalny <see cref="ScrollView"/> wewnątrz okna, który ma przewijać aktywną kontrolkę w obszar widoczny.</param>
    public static void Attach(Popup popup, ScrollView? scrollView = null)
    {
        var controller = new KeyboardController(popup, scrollView);
        controller.Initialize();
    }

    private sealed class KeyboardController
    {
        private readonly Popup _popup;
        private readonly ScrollView? _scrollView;
        private Thickness _baseMargin;
        private double _baseMaxHeight;
        private double _baseScrollMaxHeight;
        private bool _baseCaptured;
        private bool _manageFullWidth;
        private bool _isKeyboardVisible;
        private VisualElement? _lastScrolledElement;

#if ANDROID
        private Android.Views.View? _observedRootView;
        private EventHandler? _globalLayoutHandler;
#elif IOS
        private NSObject? _willShowObserver;
        private NSObject? _willChangeFrameObserver;
        private NSObject? _willHideObserver;
#endif

        public KeyboardController(Popup popup, ScrollView? scrollView)
        {
            _popup = popup;
            _scrollView = scrollView;
        }

        public void Initialize()
        {
            CaptureBaseMetrics();
            ApplyInitialFullWidth();

            _popup.HandlerChanged += OnHandlerChanged;
            _popup.HandlerChanging += OnHandlerChanging;
            _popup.Closed += OnPopupClosed;

            if (_popup.Handler != null)
            {
                AttachPlatformListeners();
            }
        }

        private void CaptureBaseMetrics()
        {
            if (_baseCaptured)
            {
                return;
            }

            _baseMargin = _popup.Margin;
            _baseMaxHeight = _popup.MaximumHeightRequest;
            _baseScrollMaxHeight = _scrollView?.MaximumHeightRequest ?? double.PositiveInfinity;
            _manageFullWidth = _popup.HorizontalOptions.Alignment == LayoutAlignment.Fill
                && (_popup.WidthRequest < 0 || double.IsNaN(_popup.WidthRequest));
            _baseCaptured = true;
        }

        private void ApplyInitialFullWidth()
        {
            if (!_manageFullWidth)
            {
                return;
            }

            var displayInfo = DeviceDisplay.Current.MainDisplayInfo;
            if (displayInfo.Width > 0 && displayInfo.Density > 0)
            {
                ApplyFullWidth(displayInfo.Width / displayInfo.Density);
            }
        }

        private void ApplyFullWidth(double availableWidthDp)
        {
            if (!_manageFullWidth || availableWidthDp <= 0)
            {
                return;
            }

            double targetWidth = Math.Max(280, availableWidthDp - _baseMargin.Left - _baseMargin.Right);
            if (double.IsNaN(_popup.WidthRequest) || _popup.WidthRequest < 0 || Math.Abs(_popup.WidthRequest - targetWidth) > 0.5)
            {
                _popup.WidthRequest = targetWidth;
            }
        }

        private void OnHandlerChanged(object? sender, EventArgs e)
        {
            DetachPlatformListeners();
            if (_popup.Handler != null)
            {
                AttachPlatformListeners();
            }
        }

        private void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
        {
            if (e.NewHandler == null)
            {
                DetachPlatformListeners();
            }
        }

        private void OnPopupClosed(object? sender, EventArgs e)
        {
            DetachPlatformListeners();
            _popup.HandlerChanged -= OnHandlerChanged;
            _popup.HandlerChanging -= OnHandlerChanging;
            _popup.Closed -= OnPopupClosed;
        }

        private void ApplyKeyboardBounds(double extraBottomMargin, double maxHeight)
        {
            CaptureBaseMetrics();

            var targetMargin = new Thickness(
                _baseMargin.Left,
                _baseMargin.Top,
                _baseMargin.Right,
                _baseMargin.Bottom + Math.Max(0, extraBottomMargin));

            double targetMaxHeight = _baseMaxHeight > 0 && !double.IsInfinity(_baseMaxHeight)
                ? Math.Min(_baseMaxHeight, maxHeight)
                : maxHeight;

            bool marginChanged = _popup.Margin != targetMargin;
            bool heightChanged = Math.Abs(_popup.MaximumHeightRequest - targetMaxHeight) > 0.5;

            if (marginChanged)
            {
                _popup.Margin = targetMargin;
            }

            if (heightChanged)
            {
                _popup.MaximumHeightRequest = targetMaxHeight;
            }

            if (_scrollView != null)
            {
                double targetScrollMax = _baseScrollMaxHeight > 0 && !double.IsInfinity(_baseScrollMaxHeight)
                    ? Math.Min(_baseScrollMaxHeight, maxHeight)
                    : maxHeight;
                if (!AreEqual(_scrollView.MaximumHeightRequest, targetScrollMax))
                {
                    _scrollView.MaximumHeightRequest = targetScrollMax;
                }
            }

            ScrollFocusedIntoViewIfNeeded();
        }

        private void RestoreBaseBounds()
        {
            if (!_baseCaptured)
            {
                return;
            }

            _isKeyboardVisible = false;
            _lastScrolledElement = null;

            if (_popup.Margin != _baseMargin)
            {
                _popup.Margin = _baseMargin;
            }

            if (!AreEqual(_popup.MaximumHeightRequest, _baseMaxHeight))
            {
                _popup.MaximumHeightRequest = _baseMaxHeight;
            }

            if (_scrollView != null && !AreEqual(_scrollView.MaximumHeightRequest, _baseScrollMaxHeight))
            {
                _scrollView.MaximumHeightRequest = _baseScrollMaxHeight;
            }
        }

        private static bool AreEqual(double a, double b)
        {
            if (double.IsPositiveInfinity(a) && double.IsPositiveInfinity(b))
            {
                return true;
            }

            if (double.IsNaN(a) && double.IsNaN(b))
            {
                return true;
            }

            return Math.Abs(a - b) < 0.5;
        }

        private async void ScrollFocusedIntoViewIfNeeded()
        {
            if (_scrollView == null)
            {
                return;
            }

            var focused = FindFocusedElement(_scrollView);
            if (focused == null)
            {
                return;
            }

            if (_isKeyboardVisible && ReferenceEquals(focused, _lastScrolledElement))
            {
                return;
            }

            _isKeyboardVisible = true;
            _lastScrolledElement = focused;

            await Task.Delay(80);
            if (_popup.Handler == null)
            {
                return;
            }

            try
            {
                await _scrollView.ScrollToAsync(focused, ScrollToPosition.MakeVisible, true);
            }
            catch
            {
                // Ignoruj ewentualne przerwanie animacji przy zamykaniu okna
            }
        }

        private static VisualElement? FindFocusedElement(Element root)
        {
            if (root is VisualElement ve && ve.IsFocused)
            {
                return ve;
            }

            if (root is IElementController controller)
            {
                foreach (var child in controller.LogicalChildren)
                {
                    var found = FindFocusedElement(child);
                    if (found != null)
                    {
                        return found;
                    }
                }
            }

            return null;
        }

        private void AttachPlatformListeners()
        {
            CaptureBaseMetrics();

#if ANDROID
            if (_popup.Handler?.PlatformView is not Android.Views.View platformView)
            {
                return;
            }

            var rootView = platformView.RootView;
            if (rootView?.ViewTreeObserver == null || !rootView.ViewTreeObserver.IsAlive)
            {
                return;
            }

            _observedRootView = rootView;
            _globalLayoutHandler = (_, _) => OnAndroidGlobalLayout();
            _observedRootView.ViewTreeObserver.GlobalLayout += _globalLayoutHandler;
            OnAndroidGlobalLayout();
#elif IOS
            ApplyIosWindowWidth(platformView);
            _willShowObserver = NSNotificationCenter.DefaultCenter.AddObserver(
                UIKeyboard.WillShowNotification,
                OnIosKeyboardShowOrChange);
            _willChangeFrameObserver = NSNotificationCenter.DefaultCenter.AddObserver(
                UIKeyboard.WillChangeFrameNotification,
                OnIosKeyboardShowOrChange);
            _willHideObserver = NSNotificationCenter.DefaultCenter.AddObserver(
                UIKeyboard.WillHideNotification,
                OnIosKeyboardHide);
#endif
        }

        private void DetachPlatformListeners()
        {
#if ANDROID
            if (_observedRootView != null && _globalLayoutHandler != null)
            {
                if (_observedRootView.ViewTreeObserver != null && _observedRootView.ViewTreeObserver.IsAlive)
                {
                    _observedRootView.ViewTreeObserver.GlobalLayout -= _globalLayoutHandler;
                }
            }

            _observedRootView = null;
            _globalLayoutHandler = null;
#elif IOS
            RemoveObserver(ref _willShowObserver);
            RemoveObserver(ref _willChangeFrameObserver);
            RemoveObserver(ref _willHideObserver);
#endif
        }

#if ANDROID
        private void OnAndroidGlobalLayout()
        {
            if (_observedRootView == null || _popup.Handler?.PlatformView is not Android.Views.View platformView)
            {
                return;
            }

            float density = platformView.Context?.Resources?.DisplayMetrics?.Density ?? 1f;
            if (density <= 0f)
            {
                density = 1f;
            }

            var visibleRect = new Android.Graphics.Rect();
            _observedRootView.GetWindowVisibleDisplayFrame(visibleRect);

            double availableWidthDp = visibleRect.Width() / density;
            if (_popup.Parent is VisualElement widthParent && widthParent.Handler?.PlatformView is Android.Views.View widthParentView && widthParentView.Width > 0)
            {
                availableWidthDp = (widthParentView.Width - widthParentView.PaddingLeft - widthParentView.PaddingRight) / density;
            }

            if (availableWidthDp > 0)
            {
                MainThread.BeginInvokeOnMainThread(() => ApplyFullWidth(availableWidthDp));
            }

            var rootInsets = ViewCompat.GetRootWindowInsets(_observedRootView);
            bool imeVisible;
            int imeBottomPx;
            int navBarBottomPx = 0;

            if (rootInsets != null)
            {
                imeVisible = rootInsets.IsVisible(WindowInsetsCompat.Type.Ime());
                imeBottomPx = rootInsets.GetInsets(WindowInsetsCompat.Type.Ime())?.Bottom ?? 0;
                navBarBottomPx = rootInsets.GetInsets(WindowInsetsCompat.Type.SystemBars())?.Bottom ?? 0;
            }
            else
            {
                int hiddenHeight = _observedRootView.Height - visibleRect.Bottom;
                imeVisible = hiddenHeight > _observedRootView.Height * 0.15;
                imeBottomPx = hiddenHeight;
            }

            if (!imeVisible || imeBottomPx <= navBarBottomPx)
            {
                MainThread.BeginInvokeOnMainThread(RestoreBaseBounds);
                return;
            }

            int contentTopPx = visibleRect.Top;
            int contentBottomPx = _observedRootView.Height - navBarBottomPx;

            if (_popup.Parent is VisualElement parentVe && parentVe.Handler?.PlatformView is Android.Views.View parentView)
            {
                int[] loc = new int[2];
                parentView.GetLocationInWindow(loc);
                contentTopPx = Math.Max(loc[1] + parentView.PaddingTop, visibleRect.Top);
                contentBottomPx = loc[1] + parentView.Height - parentView.PaddingBottom;
            }

            int overlapPx = Math.Max(0, contentBottomPx - visibleRect.Bottom);
            double extraBottomDp = overlapPx / density;
            double availableHeightDp = Math.Max(180, (visibleRect.Bottom - contentTopPx) / density);
            double maxHeightDp = Math.Max(160, availableHeightDp - _baseMargin.Top - _baseMargin.Bottom - 12);

            MainThread.BeginInvokeOnMainThread(() => ApplyKeyboardBounds(extraBottomDp, maxHeightDp));
        }
#elif IOS
        private static void RemoveObserver(ref NSObject? observer)
        {
            if (observer != null)
            {
                NSNotificationCenter.DefaultCenter.RemoveObserver(observer);
                observer.Dispose();
                observer = null;
            }
        }

        private void OnIosKeyboardShowOrChange(NSNotification notification)
        {
            if (notification.UserInfo == null || _popup.Handler?.PlatformView is not UIView platformView)
            {
                return;
            }

            var window = platformView.Window
                ?? UIApplication.SharedApplication.ConnectedScenes
                    .OfType<UIWindowScene>()
                    .SelectMany(s => s.Windows)
                    .FirstOrDefault(w => w.IsKeyWindow);

            if (window == null)
            {
                return;
            }

            CGRect screenEndFrame = UIKeyboard.FrameEndFromUserInfo(notification.UserInfo);
            CGRect windowEndFrame = window.ConvertRectFromCoordinateSpace(screenEndFrame, window.Screen.CoordinateSpace);

            if (windowEndFrame.Top >= window.Bounds.Height - 1)
            {
                MainThread.BeginInvokeOnMainThread(RestoreBaseBounds);
                return;
            }

            double contentTop = window.SafeAreaInsets.Top;
            double contentBottom = window.Bounds.Height - window.SafeAreaInsets.Bottom;

            if (_popup.Parent is VisualElement parentVe && parentVe.Handler?.PlatformView is UIView parentView)
            {
                CGRect parentRect = parentView.ConvertRectToView(parentView.Bounds, window);
                double padTop = parentVe is Layout layoutTop ? layoutTop.Padding.Top : 0;
                double padBottom = parentVe is Layout layoutBottom ? layoutBottom.Padding.Bottom : 0;
                contentTop = Math.Max(parentRect.Top + padTop, window.SafeAreaInsets.Top);
                contentBottom = parentRect.Bottom - padBottom;
            }

            double overlap = Math.Max(0, contentBottom - windowEndFrame.Top);
            double availableHeight = Math.Max(180, windowEndFrame.Top - contentTop);
            double maxHeight = Math.Max(160, availableHeight - _baseMargin.Top - _baseMargin.Bottom - 12);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                ApplyIosWindowWidth(platformView);
                ApplyKeyboardBounds(overlap, maxHeight);
            });
        }

        private void ApplyIosWindowWidth(object? platformObj)
        {
            if (!_manageFullWidth || platformObj is not UIView platformView)
            {
                return;
            }

            var window = platformView.Window
                ?? UIApplication.SharedApplication.ConnectedScenes
                    .OfType<UIWindowScene>()
                    .SelectMany(s => s.Windows)
                    .FirstOrDefault(w => w.IsKeyWindow);

            if (window == null)
            {
                return;
            }

            double availableWidth = window.Bounds.Width - window.SafeAreaInsets.Left - window.SafeAreaInsets.Right;
            if (_popup.Parent is VisualElement widthParent && widthParent.Handler?.PlatformView is UIView widthParentView && widthParentView.Bounds.Width > 0)
            {
                double padH = widthParent is Layout layout ? layout.Padding.Left + layout.Padding.Right : 0;
                availableWidth = widthParentView.Bounds.Width - padH;
            }

            ApplyFullWidth(availableWidth);
        }

        private void OnIosKeyboardHide(NSNotification notification)
        {
            MainThread.BeginInvokeOnMainThread(RestoreBaseBounds);
        }
#endif
    }
}
