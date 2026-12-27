using System.Buffers.Binary;
using OpenCvSharp;

namespace BakeryPay.Backend.Services.FacialBiometrics;

/// <summary>Subconjunto binario ISO/IEC 19794-5:2011: una representación 2D Basic en JPEG/JFIF.</summary>
public static class BasicFaceInterchangeRecord
{
    private const int GeneralHeaderLength = 17;
    private const int RepresentationHeaderLength = 19 + 17 + 11;
    private const int ImageLengthOffset = GeneralHeaderLength + RepresentationHeaderLength;
    private const int ImageOffset = ImageLengthOffset + sizeof(uint);
    private const int ImageInfoOffset = GeneralHeaderLength + 19 + 17;

    public static byte[] Create(byte[] image, double? headWidth)
    {
        var (width, height) = ReadJpegDimensions(image);
        if (headWidth is not double pixels || !double.IsFinite(pixels) || pixels <= 0)
            throw new InvalidOperationException("No se pudo estimar el ancho del rostro para el registro de intercambio.");

        var record = new byte[checked(ImageOffset + image.Length)];
        var header = record.AsSpan(0, ImageOffset);

        // Secciones 5.3 y 5.4. Una representación, sin certificación ni bloques de calidad.
        "FAC\0"u8.CopyTo(header);
        "030\0"u8.CopyTo(header[4..]);
        BinaryPrimitives.WriteUInt32BigEndian(header[8..], (uint)record.Length);
        BinaryPrimitives.WriteUInt16BigEndian(header[12..], 1);
        BinaryPrimitives.WriteUInt32BigEndian(header[GeneralHeaderLength..], (uint)(record.Length - GeneralHeaderLength));
        header.Slice(GeneralHeaderLength + 4, 9).Fill(0xff); // Fecha de captura no informada.

        // Secciones 5.5–5.9. Sin puntos de referencia. Tipo Basic y codificación JPEG son 0.
        BinaryPrimitives.WriteUInt16BigEndian(header[(ImageInfoOffset + 2)..], width);
        BinaryPrimitives.WriteUInt16BigEndian(header[(ImageInfoOffset + 4)..], height);
        header[ImageInfoOffset + 6] = GetSpatialSamplingLevel(pixels);
        BinaryPrimitives.WriteUInt32BigEndian(header[ImageLengthOffset..], (uint)image.Length);
        // Copia los bytes del JPEG después de la cabecera y conserva la imagen original.
        image.CopyTo(record, ImageOffset);
        return record;
    }

    public static byte[] ReadImage(ReadOnlySpan<byte> record)
    {
        // Comprueba el identificador y las longitudes antes de extraer la imagen.
        if (record.Length <= ImageOffset ||
            !record[..4].SequenceEqual("FAC\0"u8) || !record[4..8].SequenceEqual("030\0"u8))
            throw new InvalidOperationException("El registro facial está truncado o no tiene la cabecera FAC versión 030.");
        if (BinaryPrimitives.ReadUInt32BigEndian(record[8..]) != record.Length ||
            BinaryPrimitives.ReadUInt32BigEndian(record[GeneralHeaderLength..]) != record.Length - GeneralHeaderLength ||
            BinaryPrimitives.ReadUInt32BigEndian(record[ImageLengthOffset..]) != record.Length - ImageOffset)
            throw new InvalidOperationException("Las longitudes del registro, de la representación o de la imagen no coinciden.");
        if (BinaryPrimitives.ReadUInt16BigEndian(record[12..]) != 1 ||
            record[14..17].IndexOfAnyExcept((byte)0) >= 0 ||
            record[(GeneralHeaderLength + 4)..(GeneralHeaderLength + 13)].IndexOfAnyExcept((byte)0xff) >= 0 ||
            record[(GeneralHeaderLength + 13)..(ImageInfoOffset + 2)].IndexOfAnyExcept((byte)0) >= 0 ||
            record[ImageInfoOffset + 6] > 7 ||
            record[(ImageInfoOffset + 7)..ImageLengthOffset].IndexOfAnyExcept((byte)0) >= 0)
            throw new InvalidOperationException("El registro no pertenece al perfil Basic JPEG de una representación que admite BakeryPay.");

        // Extrae el JPEG y verifica que sus dimensiones coincidan con lo que declara el registro.
        var image = record[ImageOffset..].ToArray();
        var (width, height) = ReadJpegDimensions(image);
        if (BinaryPrimitives.ReadUInt16BigEndian(record[(ImageInfoOffset + 2)..]) != width ||
            BinaryPrimitives.ReadUInt16BigEndian(record[(ImageInfoOffset + 4)..]) != height)
            throw new InvalidOperationException("Las dimensiones del JPEG no coinciden con las del registro.");
        return image;
    }

    // Tabla 18. El motor aproxima el ancho de la cabeza con dos veces la distancia entre los ojos.
    private static byte GetSpatialSamplingLevel(double pixels) => pixels switch
    {
        <= 180 => 0,
        <= 240 => 1,
        <= 300 => 2,
        <= 370 => 3,
        <= 480 => 4,
        <= 610 => 5,
        <= 750 => 6,
        _ => 7
    };

    private static (ushort Width, ushort Height) ReadJpegDimensions(byte[] image)
    {
        // La cláusula 6.2 requiere JPEG secuencial básico en un archivo JFIF.
        var bytes = image.AsSpan();
        if (bytes.Length < 22 || !bytes[..4].SequenceEqual(new byte[] { 0xff, 0xd8, 0xff, 0xe0 }) ||
            !bytes.Slice(6, 5).SequenceEqual("JFIF\0"u8) || bytes[^2] != 0xff || bytes[^1] != 0xd9)
            throw new InvalidOperationException("La exportación facial requiere una foto JPEG/JFIF completa.");

        var offset = 2;
        while (offset + 4 <= bytes.Length && bytes[offset] == 0xff)
        {
            var marker = bytes[offset + 1];
            if (marker == 0xff)
            {
                offset++;
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset + 2)..]);
            if (length < 2 || length > bytes.Length - offset - 2 || marker == 0xda)
                break;
            if (marker == 0xc0 && length >= 8 && bytes[offset + 4] == 8)
            {
                var height = BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset + 5)..]);
                var width = BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset + 7)..]);
                if (width == 0 || height == 0 || (long)width * height > 25_000_000)
                    throw new InvalidOperationException("Las dimensiones de la foto facial son inválidas o demasiado grandes.");
                using var decoded = Cv2.ImDecode(image, ImreadModes.Color | ImreadModes.IgnoreOrientation);
                if (decoded.Empty() || decoded.Width != width || decoded.Height != height)
                    throw new InvalidOperationException("No se pudo decodificar la foto facial JPEG.");
                return (width, height);
            }

            offset += 2 + length;
        }

        throw new InvalidOperationException("La foto facial debe usar JPEG secuencial básico de 8 bits.");
    }
}
