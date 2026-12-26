using System;

namespace PulseLight.Core;

/// <summary>
/// Decodes the uncompressed WASAPI render endpoint formats into a mono analysis
/// signal without creating a second player. The strongest finite channel is
/// selected per frame: averaging signed stereo samples can erase a real signal
/// when the two channels are in opposite phase.
/// </summary>
public static class DigitalPcmDecoder {
    public static bool Supports(int bitsPerSample, bool isFloat) =>
        isFloat ? bitsPerSample == 32 : bitsPerSample is 16 or 24 or 32;

    public static int DecodeMono(ReadOnlySpan<byte> data, int channels, int bitsPerSample,
        bool isFloat, Span<float> destination) {
        if (channels < 1 || channels > 16 || !Supports(bitsPerSample, isFloat)) return 0;
        int bytesPerSample = bitsPerSample / 8;
        int blockAlign = channels * bytesPerSample;
        int frames = Math.Min(destination.Length, data.Length / blockAlign);
        for (int i = 0; i < frames; i++) {
            float strongest = 0;
            int offset = i * blockAlign;
            for (int c = 0; c < channels; c++) {
                int p = offset + c * bytesPerSample;
                double sample;
                if (isFloat) {
                    sample = BitConverter.ToSingle(data.Slice(p, 4));
                } else if (bytesPerSample == 2) {
                    sample = (short)(data[p] | data[p + 1] << 8) / 32768.0;
                } else if (bytesPerSample == 3) {
                    int value = data[p] | data[p + 1] << 8 | data[p + 2] << 16;
                    if ((value & 0x800000) != 0) value |= unchecked((int)0xff000000);
                    sample = value / 8388608.0;
                } else {
                    sample = BitConverter.ToInt32(data.Slice(p, 4)) / 2147483648.0;
                }
                if (!double.IsFinite(sample)) continue;
                float limited = (float)Math.Clamp(sample, -1.0, 1.0);
                if (Math.Abs(limited) > Math.Abs(strongest)) strongest = limited;
            }
            destination[i] = strongest;
        }
        return frames;
    }
}
