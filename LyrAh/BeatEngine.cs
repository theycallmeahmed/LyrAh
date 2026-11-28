using System;
using System.Diagnostics;
using NAudio.Wave;

namespace LyrAh;

public sealed class BeatEngine : IDisposable
{
	private WasapiLoopbackCapture? _capture;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private double _lastBeatAt = -10.0;

	private double _avgBass;

	private double _bassSmooth;

	private double _fullSmooth;

	private float _lowState;

	public double Pulse
	{
		get
		{
			double num = _clock.Elapsed.TotalSeconds - _lastBeatAt;
			if (!(num >= 0.45))
			{
				return 1.0 - num / 0.45;
			}
			return 0.0;
		}
	}

	public double BassLevel => Math.Clamp(_bassSmooth * 2.2, 0.0, 1.0);

	public double FullLevel => Math.Clamp(_fullSmooth * 1.8, 0.0, 1.0);

	public bool Running { get; private set; }

	public void Start()
	{
		if (Running)
		{
			return;
		}
		try
		{
			_capture = new WasapiLoopbackCapture();
			_capture.DataAvailable += OnData;
			_capture.StartRecording();
			Running = true;
		}
		catch
		{
			_capture = null;
			Running = false;
		}
	}

	private void OnData(object? sender, WaveInEventArgs e)
	{
		try
		{
			WaveFormat waveFormat = _capture?.WaveFormat;
			if (waveFormat == null || e.BytesRecorded < 4)
			{
				return;
			}
			int num = Math.Max(waveFormat.Channels, 1);
			int num2 = waveFormat.BitsPerSample / 8;
			if (num2 <= 0)
			{
				return;
			}
			int num3 = e.BytesRecorded / (num2 * num);
			if (num3 <= 0)
			{
				return;
			}
			bool flag = waveFormat.Encoding == WaveFormatEncoding.IeeeFloat;
			double num4 = 0.0;
			double num5 = 0.0;
			for (int i = 0; i < num3; i++)
			{
				double num6 = 0.0;
				for (int j = 0; j < num; j++)
				{
					int startIndex = (i * num + j) * num2;
					num6 += (flag ? ((double)BitConverter.ToSingle(e.Buffer, startIndex)) : ((double)BitConverter.ToInt16(e.Buffer, startIndex) / 32768.0));
				}
				num6 /= (double)num;
				_lowState += (float)(0.0196 * (num6 - (double)_lowState));
				num4 += (double)Math.Abs(_lowState);
				num5 += num6 * num6;
			}
			double num7 = num4 / (double)num3 * 3.2;
			_bassSmooth += (num7 - _bassSmooth) * 0.35;
			_fullSmooth += (Math.Sqrt(num5 / (double)num3) - _fullSmooth) * 0.3;
			_avgBass = ((_avgBass <= 0.001) ? num7 : (_avgBass * 0.985 + num7 * 0.015));
			double totalSeconds = _clock.Elapsed.TotalSeconds;
			if (num7 > Math.Max(_avgBass * 1.45, 0.012) && totalSeconds - _lastBeatAt > 0.18)
			{
				_lastBeatAt = totalSeconds;
			}
		}
		catch
		{
		}
	}

	public void Dispose()
	{
		try
		{
			_capture?.StopRecording();
			_capture?.Dispose();
		}
		catch
		{
		}
		_capture = null;
		Running = false;
	}
}
