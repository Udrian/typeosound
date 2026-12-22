using System.Buffers.Binary;
using NAudio.Wave;
using NLayer;
using NVorbis;

namespace TypeOEngine.Typedeaf.Sound.Contents;

internal sealed record DecodedAudio(byte[] Data, int Channels, int SampleRate);

internal static class AudioDecoder
{
    internal static DecodedAudio Decode(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".wav":
                using (var wav = new WaveFileReader(path))
                {
                    var format = GetPcmFormat(wav.WaveFormat);
                    if (format.Encoding != WaveFormatEncoding.Pcm)
                        throw new NotSupportedException("Only uncompressed PCM WAV files are supported.");
                    if (format.BlockAlign != wav.WaveFormat.BlockAlign)
                        throw new InvalidDataException("WAV block alignment does not match its format.");
                    if (format.BlockAlign <= 0 || wav.Length % format.BlockAlign != 0)
                        throw new InvalidDataException("WAV data does not contain complete sample frames.");
                    var samples = new WaveSource(wav, format).ToSampleProvider();
                    var audio = Read(format.Channels, format.SampleRate, samples.Read);
                    if (wav.Position != wav.Length)
                        throw new InvalidDataException("WAV audio data is truncated.");
                    return audio;
                }
            case ".ogg":
                using (var ogg = new VorbisReader(path))
                {
                    var audio = Read(ogg.Channels, ogg.SampleRate, ogg.ReadSamples);
                    if (ogg.Streams.Count > 1 || ogg.FindNextStream())
                        throw new NotSupportedException("Ogg files with multiple logical streams are not supported.");
                    return audio;
                }
            case ".mp3":
                using (var mp3 = new MpegFile(path))
                    return Read(mp3.Channels, mp3.SampleRate, mp3.ReadSamples);
            default:
                throw new NotSupportedException($"Unsupported audio file format '{Path.GetExtension(path)}'.");
        }
    }

    private static WaveFormat GetPcmFormat(WaveFormat format)
    {
        if (format.Encoding != WaveFormatEncoding.Extensible)
            return format;
        if (format is not WaveFormatExtraData extra || format.ExtraSize < 22)
            throw new InvalidDataException("WAV extensible format is incomplete.");
        var subtype = new Guid(extra.ExtraData.AsSpan(6, 16));
        if (subtype != new Guid("00000001-0000-0010-8000-00aa00389b71"))
            throw new NotSupportedException("Only uncompressed PCM WAV files are supported.");
        return new WaveFormat(format.SampleRate, format.BitsPerSample, format.Channels);
    }

    private static DecodedAudio Read(int channels, int sampleRate, Func<float[], int, int, int> read)
    {
        if (channels is not (1 or 2))
            throw new NotSupportedException($"Audio must have one or two channels, not {channels}.");
        if (sampleRate <= 0)
            throw new InvalidDataException("Audio sample rate must be positive.");

        using var output = new MemoryStream();
        var samples = new float[8192];
        var bytes = new byte[samples.Length * sizeof(short)];
        int count;
        while ((count = read(samples, 0, samples.Length)) > 0)
        {
            for (var i = 0; i < count; i++)
            {
                if (!float.IsFinite(samples[i]))
                    throw new InvalidDataException("Audio contains a non-finite sample.");
                var sample = (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * sizeof(short)), sample);
            }
            output.Write(bytes, 0, count * sizeof(short));
        }

        if (output.Length == 0 || output.Length % (channels * sizeof(short)) != 0)
            throw new InvalidDataException("Audio contains no complete sample frames.");

        return new DecodedAudio(output.ToArray(), channels, sampleRate);
    }

    private sealed class WaveSource(WaveFileReader reader, WaveFormat format) : IWaveProvider
    {
        public WaveFormat WaveFormat => format;
        public int Read(byte[] buffer, int offset, int count) => reader.Read(buffer, offset, count);
    }
}
