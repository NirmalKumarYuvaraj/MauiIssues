using System;
using System.Diagnostics;
using Android.Content;
using Android.Runtime;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using Microsoft.Maui.Graphics;
using ARect = Android.Graphics.Rect;
using Rectangle = Microsoft.Maui.Graphics.Rect;
using Size = Microsoft.Maui.Graphics.Size;

namespace Microsoft.Maui.Platform
{
	public class LayoutViewGroup : ViewGroup, ICrossPlatformLayoutBacking, IVisualTreeElementProvidable, IHandleWindowInsets
	{
		readonly ARect _clipRect = new();
		readonly Context _context;

		public bool InputTransparent { get; set; }

		public LayoutViewGroup(Context context) : base(context)
		{
			_context = context;
		}

		public LayoutViewGroup(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
		{
			var context = Context;
			ArgumentNullException.ThrowIfNull(context);
			_context = context;
		}

		public LayoutViewGroup(Context context, IAttributeSet attrs) : base(context, attrs)
		{
			_context = context;
		}

		public LayoutViewGroup(Context context, IAttributeSet attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
		{
			_context = context;
		}

		public LayoutViewGroup(Context context, IAttributeSet attrs, int defStyleAttr, int defStyleRes) : base(context, attrs, defStyleAttr, defStyleRes)
		{
			_context = context;
		}

		protected override void OnAttachedToWindow()
		{
			base.OnAttachedToWindow();
			GlobalWindowInsetListenerExtensions.SetGlobalWindowInsetListener(this, _context);
		}

		protected override void OnDetachedFromWindow()
		{
			base.OnDetachedFromWindow();
			GlobalWindowInsetListenerExtensions.RemoveGlobalWindowInsetListener(this, _context);
		}

		public bool ClipsToBounds { get; set; }

		public ICrossPlatformLayout? CrossPlatformLayout
		{
			get; set;
		}

		Graphics.Size CrossPlatformMeasure(double widthConstraint, double heightConstraint)
		{
			return CrossPlatformLayout?.CrossPlatformMeasure(widthConstraint, heightConstraint) ?? Graphics.Size.Zero;
		}

		Graphics.Size CrossPlatformArrange(Graphics.Rect bounds)
		{
			return CrossPlatformLayout?.CrossPlatformArrange(bounds) ?? Graphics.Size.Zero;
		}

		// TODO: Possibly reconcile this code with ViewHandlerExtensions.MeasureVirtualView
		// If you make changes here please review if those changes should also
		// apply to ViewHandlerExtensions.MeasureVirtualView
		protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Entry: widthSpec={widthMeasureSpec}, heightSpec={heightMeasureSpec}");

			if (CrossPlatformMeasure == null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - No CrossPlatformMeasure, using base implementation");
				base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
				return;
			}

			// Check if insets need fixing (but don't invalidate during measure)
			var needsInsetFix = CheckIfInsetsNeedFixing();
			if (needsInsetFix)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Insets need fixing, will be handled in arrange");
			}

			var deviceIndependentWidth = widthMeasureSpec.ToDouble(_context);
			var deviceIndependentHeight = heightMeasureSpec.ToDouble(_context);

			// Account for padding in available space
			var paddingLeft = _context.FromPixels(PaddingLeft);
			var paddingTop = _context.FromPixels(PaddingTop);
			var paddingRight = _context.FromPixels(PaddingRight);
			var paddingBottom = _context.FromPixels(PaddingBottom);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Device size: {deviceIndependentWidth}x{deviceIndependentHeight}, Padding: L={paddingLeft}, T={paddingTop}, R={paddingRight}, B={paddingBottom}");

			var availableWidth = Math.Max(0, deviceIndependentWidth - paddingLeft - paddingRight);
			var availableHeight = Math.Max(0, deviceIndependentHeight - paddingTop - paddingBottom);

			var widthMode = MeasureSpec.GetMode(widthMeasureSpec);
			var heightMode = MeasureSpec.GetMode(heightMeasureSpec);
			var measure = CrossPlatformMeasure(availableWidth, availableHeight);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Available size: {availableWidth}x{availableHeight}, Measured: {measure.Width}x{measure.Height}");

			// If the measure spec was exact, we should return the explicit size value, even if the content
			// measure came out to a different size
			var width = widthMode == MeasureSpecMode.Exactly ? deviceIndependentWidth : measure.Width + paddingLeft + paddingRight;
			var height = heightMode == MeasureSpecMode.Exactly ? deviceIndependentHeight : measure.Height + paddingTop + paddingBottom;

			var platformWidth = _context.ToPixels(width);
			var platformHeight = _context.ToPixels(height);

			// Minimum values win over everything
			platformWidth = Math.Max(MinimumWidth, platformWidth);
			platformHeight = Math.Max(MinimumHeight, platformHeight);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Final size: {width}x{height} ({platformWidth}x{platformHeight} pixels)");

			SetMeasuredDimension((int)platformWidth, (int)platformHeight);
		}

		// TODO: Possibly reconcile this code with ViewHandlerExtensions.MeasureVirtualView
		// If you make changes here please review if those changes should also
		// apply to ViewHandlerExtensions.MeasureVirtualView
		protected override void OnLayout(bool changed, int l, int t, int r, int b)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Entry: changed={changed}, bounds=({l},{t},{r},{b})");

			if (CrossPlatformArrange == null || _context == null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - No CrossPlatformArrange or context, exiting");
				return;
			}

			// Check if padding should change based on current safe area configuration
			var needsInsetFix = CheckIfInsetsNeedFixing();
			if (needsInsetFix)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Insets need fixing, will invalidate after arrange");
			}

			var destination = _context.ToCrossPlatformRectInReferenceFrame(l, t, r, b);

			// Account for padding in layout bounds
			var paddingLeft = _context.FromPixels(PaddingLeft);
			var paddingTop = _context.FromPixels(PaddingTop);
			var paddingRight = _context.FromPixels(PaddingRight);
			var paddingBottom = _context.FromPixels(PaddingBottom);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Destination: {destination}, Padding: L={paddingLeft}, T={paddingTop}, R={paddingRight}, B={paddingBottom}");

			destination = new Rectangle(
				destination.X + paddingLeft,
				destination.Y + paddingTop,
				Math.Max(0, destination.Width - paddingLeft - paddingRight),
				Math.Max(0, destination.Height - paddingTop - paddingBottom));

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Adjusted destination: {destination}");

			// Always run the arrange code
			CrossPlatformArrange(destination);

			if (ClipsToBounds)
			{
				_clipRect.Right = r - l;
				_clipRect.Bottom = b - t;
				ClipBounds = _clipRect;
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Clipping enabled, bounds: {_clipRect}");
			}
			else
			{
				ClipBounds = null;
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Clipping disabled");
			}

			// After arrange, fix insets if needed
			if (needsInsetFix)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Invalidating window insets after arrange");
				InvalidateWindowInsets();
			}
		}

		/// <summary>
		/// Checks if the current padding differs from what it should be based on safe area configuration.
		/// Returns true if insets need fixing, but doesn't reset or invalidate anything.
		/// </summary>
		/// <returns>True if insets need fixing, false otherwise</returns>
		bool CheckIfInsetsNeedFixing()
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Entry");

			if (CrossPlatformLayout is null || !_hasStoredOriginalPadding)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - No layout or original padding, exiting");
				return false;
			}

			var currentInsets = ViewCompat.GetRootWindowInsets(this);
			if (currentInsets is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - No current insets, exiting");
				return false;
			}

			// Calculate what the padding should be based on current safe area configuration
			var processedInsets = SafeAreaExtensions.GetAdjustedSafeAreaInsets(currentInsets, CrossPlatformLayout, _context);

			// Check if view intersects with system bars (consistent with HandleWindowInsets)
			var intersectsWithSystemBars = GlobalWindowInsetListenerExtensions.IntersectsWithSystemBars(this, currentInsets);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Processed insets: {processedInsets}, Intersects bars: {intersectsWithSystemBars}");

			int expectedPixelLeft, expectedPixelTop, expectedPixelRight, expectedPixelBottom;

			if (intersectsWithSystemBars)
			{
				// Use processed insets for padding
				expectedPixelLeft = (int)_context.ToPixels(processedInsets.Left);
				expectedPixelTop = (int)_context.ToPixels(processedInsets.Top);
				expectedPixelRight = (int)_context.ToPixels(processedInsets.Right);
				expectedPixelBottom = (int)_context.ToPixels(processedInsets.Bottom);
			}
			else
			{
				// No intersection, no padding needed
				expectedPixelLeft = 0;
				expectedPixelTop = 0;
				expectedPixelRight = 0;
				expectedPixelBottom = 0;
			}

			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Expected padding: L={expectedPixelLeft}, T={expectedPixelTop}, R={expectedPixelRight}, B={expectedPixelBottom}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Current padding: L={PaddingLeft}, T={PaddingTop}, R={PaddingRight}, B={PaddingBottom}");

			// Check if current padding differs from expected padding
			var needsFixing = PaddingLeft != expectedPixelLeft ||
				PaddingTop != expectedPixelTop ||
				PaddingRight != expectedPixelRight ||
				PaddingBottom != expectedPixelBottom;

			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Needs fixing: {needsFixing}");
			return needsFixing;
		}

		#region IHandleWindowInsets Implementation

		(int left, int top, int right, int bottom) _originalPadding;
		bool _hasStoredOriginalPadding;


		/// <summary>
		/// Updates safe area configuration and triggers window insets re-application if needed.
		/// Call this when safe area edge configuration changes.
		/// </summary>
		internal void InvalidateWindowInsets()
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] InvalidateWindowInsets - Resetting descendants and requesting insets");
			// Reset descendants and request fresh insets to avoid double padding
			GlobalWindowInsetListenerExtensions.ResetDescendantsAndRequestInsets(this, _context);
		}

		/// <summary>
		/// Resets padding on this view and all children, then invalidates measure.
		/// Called when SafeAreaEdges configuration changes.
		/// </summary>
		internal void ResetPaddingAndInvalidateMeasure()
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetPaddingAndInvalidateMeasure - Resetting padding and invalidating measure");

			// Reset padding on this view and all children
			ResetPaddingRecursively(this);

			// Invalidate measure to trigger new measure/layout pass
			RequestLayout();
		}

		/// <summary>
		/// Recursively resets padding on a view and all its children to original values.
		/// </summary>
		static void ResetPaddingRecursively(View view)
		{
			if (view is IHandleWindowInsets insetHandler)
			{
				insetHandler.ResetWindowInsets(view);
			}

			if (view is ViewGroup viewGroup)
			{
				for (int i = 0; i < viewGroup.ChildCount; i++)
				{
					var child = viewGroup.GetChildAt(i);
					if (child is not null)
					{
						ResetPaddingRecursively(child);
					}
				}
			}
		}

		public WindowInsetsCompat? HandleWindowInsets(View view, WindowInsetsCompat insets)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Entry");

			if (CrossPlatformLayout is null || insets is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - No layout or insets, returning original insets");
				return insets;
			}

			if (!_hasStoredOriginalPadding)
			{
				_originalPadding = (PaddingLeft, PaddingTop, PaddingRight, PaddingBottom);
				_hasStoredOriginalPadding = true;
				System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Stored original padding: L={_originalPadding.left}, T={_originalPadding.top}, R={_originalPadding.right}, B={_originalPadding.bottom}");
			}

			var processedInsets = SafeAreaExtensions.GetAdjustedSafeAreaInsets(insets, CrossPlatformLayout, _context);

			var intersectsWithSystemBars = GlobalWindowInsetListenerExtensions.IntersectsWithSystemBars(view, insets);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Processed insets: {processedInsets}, Intersects bars: {intersectsWithSystemBars}");

			if (intersectsWithSystemBars)
			{
				var pixelsLeft = (int)_context.ToPixels(processedInsets.Left);
				var pixelsTop = (int)_context.ToPixels(processedInsets.Top);
				var pixelsRight = (int)_context.ToPixels(processedInsets.Right);
				var pixelsBottom = (int)_context.ToPixels(processedInsets.Bottom);

				System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Applying padding: L={pixelsLeft}, T={pixelsTop}, R={pixelsRight}, B={pixelsBottom}");

				// Apply all insets to content view group
				SetPadding(pixelsLeft, pixelsTop, pixelsRight, pixelsBottom);

				if (processedInsets.Top > 0 || processedInsets.Bottom > 0 || processedInsets.Left > 0 || processedInsets.Right > 0)
				{
					System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Consuming insets");
					// Consume all insets since we handled them
					return WindowInsetsCompat.Consumed;
				}
			}

			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Returning original insets");
			return insets;
		}

		public void ResetWindowInsets(View view)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - Entry");

			if (_hasStoredOriginalPadding)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - Restoring original padding: L={_originalPadding.left}, T={_originalPadding.top}, R={_originalPadding.right}, B={_originalPadding.bottom}");
				SetPadding(_originalPadding.left, _originalPadding.top, _originalPadding.right, _originalPadding.bottom);
			}
			else
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - No original padding stored");
			}
		}

		#endregion

		public override bool OnTouchEvent(MotionEvent? e)
		{
			if (InputTransparent)
			{
				return false;
			}

			return base.OnTouchEvent(e);
		}

		IVisualTreeElement? IVisualTreeElementProvidable.GetElement()
		{
			if (CrossPlatformLayout is IVisualTreeElement layoutElement &&
				layoutElement.IsThisMyPlatformView(this))
			{
				return layoutElement;
			}

			return null;
		}
	}
}
