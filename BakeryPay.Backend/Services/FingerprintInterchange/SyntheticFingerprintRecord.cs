using System.Buffers.Binary;

namespace BakeryPay.Backend.Services.FingerprintInterchange;

internal static class SyntheticFingerprintRecord
{
    // Muestra fija de laboratorio. Las minucias no proceden de un sensor ni se vinculan a una cuenta.
    public static byte[] Create() => Encode([new(42, 75, 32, 1), new(90, 120, 96, 2), new(164, 212, 160, 1)]);

    private static byte[] Encode(Minutia[] minutiae)
    {
        const int headerSize = 15;
        const int sampleHeaderSize = 31;
        const int minutiaSize = 5;
        const int width = 256;
        const int height = 320;
        if (minutiae.Length is < 1 or > byte.MaxValue ||
            minutiae.Any(point => point.X is < 0 or >= width || point.Y is < 0 or >= height ||
                point.Angle is < 0 or > byte.MaxValue || point.Type is < 1 or > 2))
            throw new InvalidOperationException("El conjunto de minucias sintéticas contiene valores fuera de rango.");
        // ISO/IEC 19794-2:2011, registro fuera de tarjeta con una vista y sin extensiones.
        var record = new byte[headerSize + sampleHeaderSize + 1 + minutiaSize * minutiae.Length + 2];
        "FMR\0"u8.CopyTo(record);
        "030\0"u8.CopyTo(record.AsSpan(4));
        BinaryPrimitives.WriteUInt32BigEndian(record.AsSpan(8), (uint)record.Length);
        BinaryPrimitives.WriteUInt16BigEndian(record.AsSpan(12), 1);
        var sample = record.AsSpan(headerSize);
        BinaryPrimitives.WriteUInt32BigEndian(sample, (uint)sample.Length);
        sample.Slice(4, 9).Fill(0xff); // Datos ficticios sin fecha ni dispositivo de captura.
        sample[19] = 2; // Índice derecho.
        BinaryPrimitives.WriteUInt16BigEndian(sample[21..], 197); // Píxeles por centímetro.
        BinaryPrimitives.WriteUInt16BigEndian(sample[23..], 197);
        BinaryPrimitives.WriteUInt16BigEndian(sample[26..], width);
        BinaryPrimitives.WriteUInt16BigEndian(sample[28..], height);
        sample[30] = minutiaSize << 4;
        // Tras la cabecera de la vista se escribe el conteo y cada minucia en el orden de la muestra.
        sample[sampleHeaderSize] = (byte)minutiae.Length;
        for (var i = 0; i < minutiae.Length; i++)
        {
            var point = minutiae[i];
            var bytes = sample[(sampleHeaderSize + 1 + i * minutiaSize)..];
            BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)((point.Type << 14) | point.X));
            BinaryPrimitives.WriteUInt16BigEndian(bytes[2..], (ushort)point.Y);
            bytes[4] = (byte)point.Angle;
        }
        return record;
    }

    private sealed record Minutia(int X, int Y, int Angle, int Type);
}
