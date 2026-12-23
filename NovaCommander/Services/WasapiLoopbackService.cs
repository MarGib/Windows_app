using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace NovaCommander.Services;

// Zero-dependency native Windows Core Audio (WASAPI Loopback) + in-house Cooley-Tukey FFT
public sealed class WasapiLoopbackService : IDisposable
{
    private Thread? _thread;
    private volatile bool _running;
    private readonly object _lock = new();

    public float[] Waveform { get; } = new float[128];
    public float[] Spectrum { get; } = new float[28];
    public bool IsActive { get; private set; }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "NovaWasapiLoopback" };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        try { _thread?.Join(250); } catch { }
        IsActive = false;
    }

    public void Dispose() => Stop();

    private void CaptureLoop()
    {
        IAudioClient? audioClient = null;
        IAudioCaptureClient? captureClient = null;
        IntPtr formatPtr = IntPtr.Zero;

        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device);
            Guid iidAudioClient = typeof(IAudioClient).GUID;
            device.Activate(ref iidAudioClient, 1 /* CLSCTX_INPROC_SERVER */, IntPtr.Zero, out var objClient);
            audioClient = (IAudioClient)objClient;

            audioClient.GetMixFormat(out formatPtr);
            var fmt = Marshal.PtrToStructure<WAVEFORMATEX>(formatPtr);
            int channels = Math.Max(1, (int)fmt.nChannels);
            int blockAlign = Math.Max(4, (int)fmt.nBlockAlign);
            bool isFloat = fmt.wFormatTag == 3 || (fmt.wFormatTag == 0xFFFE && fmt.wBitsPerSample == 32);

            const uint AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;
            audioClient.Initialize(0 /* Shared */, AUDCLNT_STREAMFLAGS_LOOPBACK, 100_000_0 /* 100ms */, 0, formatPtr, Guid.Empty);

            Guid iidCapture = typeof(IAudioCaptureClient).GUID;
            audioClient.GetService(ref iidCapture, out var objCap);
            captureClient = (IAudioCaptureClient)objCap;
            audioClient.Start();
            IsActive = true;

            const int fftSize = 256;
            float[] ring = new float[fftSize];
            int ringIdx = 0;
            float[] re = new float[fftSize];
            float[] im = new float[fftSize];

            while (_running)
            {
                captureClient.GetNextPacketSize(out uint packetLen);
                if (packetLen == 0)
                {
                    Thread.Sleep(12);
                    continue;
                }

                while (packetLen > 0 && _running)
                {
                    captureClient.GetBuffer(out IntPtr dataPtr, out uint frames, out uint flags, out _, out _);
                    int n = (int)frames;
                    bool silent = (flags & 2 /* AUDCLNT_BUFFERFLAGS_SILENT */) != 0;

                    for (int i = 0; i < n; i++)
                    {
                        float sample = 0f;
                        if (!silent && dataPtr != IntPtr.Zero)
                        {
                            int byteOffset = i * blockAlign;
                            if (isFloat)
                            {
                                float sum = 0f;
                                for (int c = 0; c < channels; c++)
                                    sum += BitConverter.ToSingle(ReadBytes(dataPtr, byteOffset + c * 4, 4), 0);
                                sample = sum / channels;
                            }
                            else if (fmt.wBitsPerSample == 16)
                            {
                                float sum = 0f;
                                for (int c = 0; c < channels; c++)
                                    sum += BitConverter.ToInt16(ReadBytes(dataPtr, byteOffset + c * 2, 2), 0) / 32768f;
                                sample = sum / channels;
                            }
                        }
                        ring[ringIdx] = sample;
                        ringIdx = (ringIdx + 1) & (fftSize - 1);
                    }
                    captureClient.ReleaseBuffer(frames);
                    captureClient.GetNextPacketSize(out packetLen);
                }

                // Compute Hann-windowed FFT
                for (int i = 0; i < fftSize; i++)
                {
                    float w = 0.5f * (1f - (float)Math.Cos(2.0 * Math.PI * i / (fftSize - 1)));
                    re[i] = ring[(ringIdx + i) & (fftSize - 1)] * w;
                    im[i] = 0f;
                }
                Fft(re, im);

                lock (_lock)
                {
                    for (int i = 0; i < Waveform.Length; i++)
                        Waveform[i] = ring[(ringIdx + fftSize - Waveform.Length + i) & (fftSize - 1)];

                    int bins = Spectrum.Length;
                    int half = fftSize / 2;
                    for (int b = 0; b < bins; b++)
                    {
                        // Logarithmic band mapping like Winamp
                        int start = Math.Max(1, (int)(Math.Pow(half, b / (double)bins)));
                        int end = Math.Max(start + 1, (int)(Math.Pow(half, (b + 1) / (double)bins)));
                        if (end > half) end = half;
                        float mag = 0f;
                        for (int k = start; k < end; k++)
                        {
                            float m = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                            if (m > mag) mag = m;
                        }
                        float val = Math.Min(1f, mag * 0.32f * (1f + b * 0.08f));
                        Spectrum[b] = val;
                    }
                }
            }

            audioClient.Stop();
        }
        catch
        {
            IsActive = false;
        }
        finally
        {
            if (formatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(formatPtr);
            if (captureClient != null) Marshal.ReleaseComObject(captureClient);
            if (audioClient != null) Marshal.ReleaseComObject(audioClient);
        }
    }

    private static byte[] ReadBytes(IntPtr ptr, int offset, int count)
    {
        byte[] tmp = new byte[count];
        Marshal.Copy(IntPtr.Add(ptr, offset), tmp, 0, count);
        return tmp;
    }

    // In-place radix-2 Cooley-Tukey FFT
    private static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2.0 * Math.PI / len;
            float wlenRe = (float)Math.Cos(ang);
            float wlenIm = (float)Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float wRe = 1f, wIm = 0f;
                for (int j = 0; j < len / 2; j++)
                {
                    float uRe = re[i + j], uIm = im[i + j];
                    float vRe = re[i + j + len / 2] * wRe - im[i + j + len / 2] * wIm;
                    float vIm = re[i + j + len / 2] * wIm + im[i + j + len / 2] * wRe;
                    re[i + j] = uRe + vRe; im[i + j] = uIm + vIm;
                    re[i + j + len / 2] = uRe - vRe; im[i + j + len / 2] = uIm - vIm;
                    float nextRe = wRe * wlenRe - wIm * wlenIm;
                    wIm = wRe * wlenIm + wIm * wlenRe;
                    wRe = nextRe;
                }
            }
        }
    }

    public void CopySnapshot(float[] waveOut, float[] specOut)
    {
        lock (_lock)
        {
            Array.Copy(Waveform, waveOut, Math.Min(Waveform.Length, waveOut.Length));
            Array.Copy(Spectrum, specOut, Math.Min(Spectrum.Length, specOut.Length));
        }
    }

    // Minimal Core Audio COM Interfaces
    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        int Initialize(int shareMode, uint streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, Guid audioSessionGuid);
        int GetBufferSize(out uint pNumBufferFrames);
        int GetStreamLatency(out long phnsLatency);
        int GetCurrentPadding(out uint pNumPaddingFrames);
        int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
        int GetMixFormat(out IntPtr ppDeviceFormat);
        int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        int Start();
        int Stop();
        int Reset();
        int SetEventHandle(IntPtr eventHandle);
        int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioCaptureClient
    {
        int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
        int ReleaseBuffer(uint numFramesRead);
        int GetNextPacketSize(out uint pNumFramesInNextPacket);
    }
}
