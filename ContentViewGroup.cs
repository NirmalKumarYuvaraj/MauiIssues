using System;
using Android.Content;
using Android.Graphics;
using Android.Runtime;
using Android.Util;
using Android.Views;
using AndroidX.Core.View;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;
using Rectangle = Microsoft.Maui.Graphics.Rect;

namespace Microsoft.Maui.Platform
{
	public class ContentViewGroup : PlatformContentViewGroup, ICrossPlatformLayoutBacking, IVisualTreeElementProvidable, IHandleWindowInsets
	{
		IBorderStroke? _clip;
		readonly Context _context;

		public ContentViewGroup(Context context) : base(context)
		{
			_context = context;
		}

		public ContentViewGroup(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
		{
			var context = Context;
			ArgumentNullException.ThrowIfNull(context);
			_context = context;
		}

		public ContentViewGroup(Context context, IAttributeSet attrs) : base(context, attrs)
		{
			_context = context;
		}

		public ContentViewGroup(Context context, IAttributeSet attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
		{
			_context = context;
		}

		public ContentViewGroup(Context context, IAttributeSet attrs, int defStyleAttr, int defStyleRes) : base(context, attrs, defStyleAttr, defStyleRes)
		{
			_context = context;
		}

		protected override void OnAttachedToWindow()
		{
			base.OnAttachedToWindow();

			// If we're inside a ScrollView, we don't need to set the global listener
			// ScrollViews handle their own insets
			if (Parent is not MauiScrollView)
			{
				GlobalWindowInsetListenerExtensions.SetGlobalWindowInsetListener(this, _context);
			}
		}

		protected override void OnDetachedFromWindow()
		{
			base.OnDetachedFromWindow();
			GlobalWindowInsetListenerExtensions.RemoveGlobalWindowInsetListener(this, _context);
		}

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

		protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Start: widthSpec={widthMeasureSpec}, heightSpec={heightMeasureSpec}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Current padding: L={PaddingLeft}, T={PaddingTop}, R={PaddingRight}, B={PaddingBottom}");

			if (CrossPlatformLayout is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - No CrossPlatformLayout, using base measure");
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

			var availableWidth = Math.Max(0, deviceIndependentWidth - paddingLeft - paddingRight);
			var availableHeight = Math.Max(0, deviceIndependentHeight - paddingTop - paddingBottom);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Device independent size: {deviceIndependentWidth}x{deviceIndependentHeight}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Padding: L={paddingLeft}, T={paddingTop}, R={paddingRight}, B={paddingBottom}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Available size: {availableWidth}x{availableHeight}");

			var widthMode = MeasureSpec.GetMode(widthMeasureSpec);
			var heightMode = MeasureSpec.GetMode(heightMeasureSpec);
			var measure = CrossPlatformMeasure(availableWidth, availableHeight);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Cross platform measure result: {measure}");

			// If the measure spec was exact, we should return the explicit size value, even if the content
			// measure came out to a different size
			var width = widthMode == MeasureSpecMode.Exactly ? deviceIndependentWidth : measure.Width + paddingLeft + paddingRight;
			var height = heightMode == MeasureSpecMode.Exactly ? deviceIndependentHeight : measure.Height + paddingTop + paddingBottom;

			var platformWidth = _context.ToPixels(width);
			var platformHeight = _context.ToPixels(height);

			// Minimum values win over everything
			platformWidth = Math.Max(MinimumWidth, platformWidth);
			platformHeight = Math.Max(MinimumHeight, platformHeight);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnMeasure - Final size: {platformWidth}x{platformHeight}");

			SetMeasuredDimension((int)platformWidth, (int)platformHeight);
		}

		protected override void OnLayout(bool changed, int left, int top, int right, int bottom)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Start: changed={changed}, bounds=({left},{top},{right},{bottom})");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Current padding: L={PaddingLeft}, T={PaddingTop}, R={PaddingRight}, B={PaddingBottom}");

			if (CrossPlatformLayout is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - No CrossPlatformLayout, returning");
				return;
			}

			// Check if padding should change based on current safe area configuration
			var needsInsetFix = CheckIfInsetsNeedFixing();
			if (needsInsetFix)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Insets need fixing, will invalidate after arrange");
			}

			var destination = _context.ToCrossPlatformRectInReferenceFrame(left, top, right, bottom);

			// Account for padding in layout bounds
			var paddingLeft = _context.FromPixels(PaddingLeft);
			var paddingTop = _context.FromPixels(PaddingTop);
			var paddingRight = _context.FromPixels(PaddingRight);
			var paddingBottom = _context.FromPixels(PaddingBottom);

			destination = new Rectangle(
				destination.X + paddingLeft,
				destination.Y + paddingTop,
				Math.Max(0, destination.Width - paddingLeft - paddingRight),
				Math.Max(0, destination.Height - paddingTop - paddingBottom));

			System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Adjusted destination: {destination}");

			// Always run the arrange code
			CrossPlatformArrange(destination);

			// After arrange, fix insets if needed
			if (needsInsetFix)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] OnLayout - Invalidating window insets after arrange");
				InvalidateWindowInsets();
			}
		}

		internal IBorderStroke? Clip
		{
			get => _clip;
			set
			{
				_clip = value;
				// NOTE: calls PostInvalidate()
				SetHasClip(_clip is not null);
			}
		}

		protected override Path? GetClipPath(int width, int height)
		{
			if (Clip is null || Clip?.Shape is null)
				return null;

			float density = _context.GetDisplayDensity();
			float strokeThickness = (float)Clip.StrokeThickness;

			// We need to inset the content clipping by the width of the stroke on both sides
			// (top and bottom, left and right), so we remove it twice from the total width/height 
			var strokeInset = 2 * strokeThickness;
			float w = (width / density) - strokeInset;
			float h = (height / density) - strokeInset;
			float x = strokeThickness;
			float y = strokeThickness;
			IShape clipShape = Clip.Shape;

			var bounds = new Graphics.RectF(x, y, w, h);

			Path? platformPath = clipShape.ToPlatform(bounds, strokeThickness, density, true);
			return platformPath;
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

		/// <summary>
		/// Checks if the current padding differs from what it should be based on safe area configuration.
		/// Returns true if insets need fixing, but doesn't reset or invalidate anything.
		/// </summary>
		/// <returns>True if insets need fixing, false otherwise</returns>
		bool CheckIfInsetsNeedFixing()
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Start");

			if (CrossPlatformLayout is null || !_hasStoredOriginalPadding)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - No layout or no stored padding, returning false");
				return false;
			}

			var currentInsets = ViewCompat.GetRootWindowInsets(this);
			if (currentInsets is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - No current insets, returning false");
				return false;
			}

			// Calculate what the padding should be based on current safe area configuration
			var processedInsets = SafeAreaExtensions.GetAdjustedSafeAreaInsets(currentInsets, CrossPlatformLayout, _context);

			// Check if view intersects with system bars (consistent with HandleWindowInsets)
			var intersectsWithSystemBars = GlobalWindowInsetListenerExtensions.IntersectsWithSystemBars(this, currentInsets);

			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Intersects with system bars: {intersectsWithSystemBars}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] CheckIfInsetsNeedFixing - Processed insets: L={processedInsets.Left}, T={processedInsets.Top}, R={processedInsets.Right}, B={processedInsets.Bottom}");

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
			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Start");

			if (CrossPlatformLayout is null || insets is null)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - No layout or insets, returning insets");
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

			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Intersects with system bars: {intersectsWithSystemBars}");
			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Processed insets: L={processedInsets.Left}, T={processedInsets.Top}, R={processedInsets.Right}, B={processedInsets.Bottom}");

			if (intersectsWithSystemBars)
			{
				var pixelLeft = (int)_context.ToPixels(processedInsets.Left);
				var pixelTop = (int)_context.ToPixels(processedInsets.Top);
				var pixelRight = (int)_context.ToPixels(processedInsets.Right);
				var pixelBottom = (int)_context.ToPixels(processedInsets.Bottom);

				System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Setting padding: L={pixelLeft}, T={pixelTop}, R={pixelRight}, B={pixelBottom}");

				// Apply all insets to content view group
				SetPadding(pixelLeft, pixelTop, pixelRight, pixelBottom);

				if (processedInsets.Top > 0 || processedInsets.Bottom > 0 || processedInsets.Left > 0 || processedInsets.Right > 0)
				{
					System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Consuming insets and returning WindowInsetsCompat.Consumed");
					// Consume all insets since we handled them
					return WindowInsetsCompat.Consumed;
				}
			}

			System.Diagnostics.Debug.WriteLine($"[SafeArea] HandleWindowInsets - Returning original insets");
			return insets;
		}

		public void ResetWindowInsets(View view)
		{
			System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - Start");

			if (_hasStoredOriginalPadding)
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - Resetting to original padding: L={_originalPadding.left}, T={_originalPadding.top}, R={_originalPadding.right}, B={_originalPadding.bottom}");
				SetPadding(_originalPadding.left, _originalPadding.top, _originalPadding.right, _originalPadding.bottom);
			}
			else
			{
				System.Diagnostics.Debug.WriteLine($"[SafeArea] ResetWindowInsets - No original padding stored");
			}
		}

		#endregion
	}
}