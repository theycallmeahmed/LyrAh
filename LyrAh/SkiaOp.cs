using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace LyrAh;

internal sealed class SkiaOp : ICustomDrawOperation, IEquatable<ICustomDrawOperation>, IDisposable
{
	private readonly Action<SKCanvas> _draw;

	public Rect Bounds { get; }

	public SkiaOp(Rect bounds, Action<SKCanvas> draw)
	{
		Bounds = bounds;
		_draw = draw;
	}

	public void Dispose()
	{
	}

	public bool HitTest(Point p)
	{
		return Bounds.Contains(p);
	}

	public bool Equals(ICustomDrawOperation? other)
	{
		return this == other;
	}

	public void Render(ImmediateDrawingContext context)
	{
		if (!(context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is ISkiaSharpApiLeaseFeature skiaSharpApiLeaseFeature))
		{
			return;
		}
		using ISkiaSharpApiLease skiaSharpApiLease = skiaSharpApiLeaseFeature.Lease();
		_draw(skiaSharpApiLease.SkCanvas);
	}
}
