using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace x_pad.Services;

/// <summary>
/// Import-only Apple <c>bplist00</c> reader. Emits the same JSON-shaped values
/// as the XML plist converter so theme loading can reuse <c>LoadText</c>.
/// </summary>
internal static class BinaryPlist
{
    private const int TrailerSize = 32;
    private const int HeaderSize = 8;
    private const int MaxDepth = 64;
    private static readonly byte[] Magic = "bplist00"u8.ToArray();

    public static bool IsBinary(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= Magic.Length && bytes[..Magic.Length].SequenceEqual(Magic);

    public static string ToJson(byte[] bytes)
    {
        if (bytes == null || bytes.Length < HeaderSize + TrailerSize)
            throw new InvalidDataException("Binary theme plist is truncated.");
        if (!IsBinary(bytes))
            throw new InvalidDataException("Theme file is not a binary plist.");

        try
        {
            var parser = new Parser(bytes);
            return JsonSerializer.Serialize(parser.Parse());
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Binary theme plist could not be parsed.", ex);
        }
    }

    private sealed class Parser
    {
        private readonly byte[] _data;
        private readonly int _objectRefSize;
        private readonly int _objectCount;
        private readonly int _topObject;
        private readonly int _offsetTableOffset;
        private readonly int[] _offsets;
        private readonly object?[] _cache;
        private readonly bool[] _cached;
        private readonly bool[] _visiting;

        public Parser(byte[] data)
        {
            _data = data;
            var trailer = data.Length - TrailerSize;
            var offsetIntSize = data[trailer + 6];
            _objectRefSize = data[trailer + 7];
            var objectCount = ReadUInt64(data, trailer + 8);
            var topObject = ReadUInt64(data, trailer + 16);
            var offsetTableOffset = ReadUInt64(data, trailer + 24);

            if (offsetIntSize is < 1 or > 8 || _objectRefSize is < 1 or > 8)
                throw new InvalidDataException("Binary theme plist has an invalid trailer.");
            if (objectCount == 0 || objectCount > (ulong)data.Length)
                throw new InvalidDataException("Binary theme plist object count is invalid.");
            if (topObject >= objectCount)
                throw new InvalidDataException("Binary theme plist top object is invalid.");
            if (offsetTableOffset < HeaderSize || offsetTableOffset > (ulong)trailer)
                throw new InvalidDataException("Binary theme plist offset table is invalid.");

            _objectCount = (int)objectCount;
            _topObject = (int)topObject;
            _offsetTableOffset = (int)offsetTableOffset;

            var tableBytes = checked(_objectCount * offsetIntSize);
            if (_offsetTableOffset + tableBytes > trailer)
                throw new InvalidDataException("Binary theme plist offset table is truncated.");

            _offsets = new int[_objectCount];
            for (var i = 0; i < _objectCount; i++)
            {
                var raw = ReadUIntN(data, _offsetTableOffset + i * offsetIntSize, offsetIntSize);
                if (raw < HeaderSize || raw >= (ulong)_offsetTableOffset)
                    throw new InvalidDataException("Binary theme plist object offset is out of range.");
                _offsets[i] = (int)raw;
            }

            _cache = new object?[_objectCount];
            _cached = new bool[_objectCount];
            _visiting = new bool[_objectCount];
        }

        public object? Parse() => ReadObject(_topObject, depth: 0);

        private object? ReadObject(int index, int depth)
        {
            if (depth > MaxDepth)
                throw new InvalidDataException("Binary theme plist is nested too deeply.");
            if ((uint)index >= (uint)_objectCount)
                throw new InvalidDataException("Binary theme plist object reference is out of range.");
            if (_visiting[index])
                throw new InvalidDataException("Binary theme plist contains a cycle.");
            if (_cached[index])
                return _cache[index];

            _visiting[index] = true;
            try
            {
                var value = ReadObjectAt(_offsets[index], depth);
                _cache[index] = value;
                _cached[index] = true;
                return value;
            }
            finally
            {
                _visiting[index] = false;
            }
        }

        private object? ReadObjectAt(int offset, int depth)
        {
            Ensure(offset, 1);
            var marker = _data[offset];
            var type = marker & 0xF0;
            var info = marker & 0x0F;

            return type switch
            {
                0x00 => ReadSimple(info),
                0x10 => ReadInteger(offset, info),
                0x20 => ReadReal(offset, info),
                0x30 => ReadDate(offset, info),
                0x40 => ReadData(offset, info),
                0x50 => ReadAsciiString(offset, info),
                0x60 => ReadUtf16String(offset, info),
                0x80 => ReadUid(offset, info),
                0xA0 => ReadArray(offset, info, depth),
                0xD0 => ReadDict(offset, info, depth),
                _ => throw new InvalidDataException($"Unsupported binary plist marker 0x{marker:X2}.")
            };
        }

        private static object? ReadSimple(int info) => info switch
        {
            0x00 => null,
            0x08 => false,
            0x09 => true,
            _ => throw new InvalidDataException($"Unsupported binary plist simple value 0x{info:X}.")
        };

        private long ReadInteger(int offset, int info)
        {
            var size = IntegerByteCount(info);
            Ensure(offset + 1, size);
            return ReadSignedBigEndian(_data, offset + 1, size);
        }

        private static double ReadRealBits(byte[] data, int offset, int info)
        {
            if (info == 2)
            {
                var bits = (int)ReadUIntN(data, offset + 1, 4);
                return BitConverter.Int32BitsToSingle(bits);
            }

            if (info == 3)
            {
                var bits = unchecked((long)ReadUIntN(data, offset + 1, 8));
                return BitConverter.Int64BitsToDouble(bits);
            }

            throw new InvalidDataException("Binary theme plist real value has an invalid size.");
        }

        private double ReadReal(int offset, int info)
        {
            var size = info == 2 ? 4 : info == 3 ? 8 : 0;
            if (size == 0)
                throw new InvalidDataException("Binary theme plist real value has an invalid size.");
            Ensure(offset + 1, size);
            return ReadRealBits(_data, offset, info);
        }

        private string ReadDate(int offset, int info)
        {
            if (info != 3)
                throw new InvalidDataException("Binary theme plist date value is invalid.");
            Ensure(offset + 1, 8);
            var bits = unchecked((long)ReadUIntN(_data, offset + 1, 8));
            var seconds = BitConverter.Int64BitsToDouble(bits);
            var stamp = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds);
            return stamp.ToString("o");
        }

        private string ReadData(int offset, int info)
        {
            var (count, payload) = ReadCountedPayload(offset, info, elementSize: 1);
            return Convert.ToBase64String(_data, payload, count);
        }

        private string ReadAsciiString(int offset, int info)
        {
            var (count, payload) = ReadCountedPayload(offset, info, elementSize: 1);
            return Encoding.ASCII.GetString(_data, payload, count);
        }

        private string ReadUtf16String(int offset, int info)
        {
            var (count, payload) = ReadCountedPayload(offset, info, elementSize: 2);
            return Encoding.BigEndianUnicode.GetString(_data, payload, count * 2);
        }

        private long ReadUid(int offset, int info)
        {
            var size = info + 1;
            if (size is < 1 or > 8)
                throw new InvalidDataException("Binary theme plist UID has an invalid size.");
            Ensure(offset + 1, size);
            return (long)ReadUIntN(_data, offset + 1, size);
        }

        private List<object?> ReadArray(int offset, int info, int depth)
        {
            var (count, payload) = ReadRefTable(offset, info, refsPerItem: 1);
            var list = new List<object?>(count);
            for (var i = 0; i < count; i++)
            {
                var index = ReadRef(payload + i * _objectRefSize);
                list.Add(ReadObject(index, depth + 1));
            }

            return list;
        }

        private Dictionary<string, object?> ReadDict(int offset, int info, int depth)
        {
            var (count, payload) = ReadRefTable(offset, info, refsPerItem: 2);
            var map = new Dictionary<string, object?>(count, StringComparer.Ordinal);
            for (var i = 0; i < count; i++)
            {
                var keyIndex = ReadRef(payload + i * _objectRefSize);
                var valueIndex = ReadRef(payload + (count + i) * _objectRefSize);
                if (ReadObject(keyIndex, depth + 1) is not string key)
                    throw new InvalidDataException("Binary theme plist dict key is not a string.");
                map[key] = ReadObject(valueIndex, depth + 1);
            }

            return map;
        }

        private int ReadRef(int offset) =>
            (int)ReadUIntN(_data, offset, _objectRefSize);

        private (int Count, int PayloadOffset) ReadCountedPayload(int offset, int info, int elementSize)
        {
            var (count, headerBytes) = ReadCount(offset, info);
            var payload = offset + headerBytes;
            var bytes = checked(count * elementSize);
            Ensure(payload, bytes);
            if (payload + bytes > _offsetTableOffset)
                throw new InvalidDataException("Binary theme plist payload overruns the offset table.");
            return (count, payload);
        }

        private (int Count, int PayloadOffset) ReadRefTable(int offset, int info, int refsPerItem)
        {
            var (count, headerBytes) = ReadCount(offset, info);
            var payload = offset + headerBytes;
            var bytes = checked(count * refsPerItem * _objectRefSize);
            Ensure(payload, bytes);
            if (payload + bytes > _offsetTableOffset)
                throw new InvalidDataException("Binary theme plist references overrun the offset table.");
            return (count, payload);
        }

        private (int Count, int HeaderBytes) ReadCount(int offset, int info)
        {
            if (info != 0x0F)
                return (info, 1);

            Ensure(offset + 1, 1);
            var intMarker = _data[offset + 1];
            if ((intMarker & 0xF0) != 0x10)
                throw new InvalidDataException("Binary theme plist length is not an integer.");

            var size = IntegerByteCount(intMarker & 0x0F);
            Ensure(offset + 2, size);
            var raw = ReadUIntN(_data, offset + 2, size);
            if (raw > int.MaxValue)
                throw new InvalidDataException("Binary theme plist length is too large.");
            return ((int)raw, 2 + size);
        }

        private static int IntegerByteCount(int info) => info switch
        {
            0 => 1,
            1 => 2,
            2 => 4,
            3 => 8,
            _ => throw new InvalidDataException("Binary theme plist integer has an invalid size.")
        };

        private void Ensure(int offset, int length)
        {
            if (offset < 0 || length < 0 || offset > _data.Length - length)
                throw new InvalidDataException("Binary theme plist is truncated.");
        }
    }

    private static ulong ReadUInt64(byte[] data, int offset) => ReadUIntN(data, offset, 8);

    private static ulong ReadUIntN(byte[] data, int offset, int size)
    {
        if (offset < 0 || size < 1 || offset > data.Length - size)
            throw new InvalidDataException("Binary theme plist is truncated.");

        ulong value = 0;
        for (var i = 0; i < size; i++)
            value = (value << 8) | data[offset + i];
        return value;
    }

    private static long ReadSignedBigEndian(byte[] data, int offset, int size)
    {
        var unsigned = ReadUIntN(data, offset, size);
        if (size == 8)
            return unchecked((long)unsigned);

        var shift = (8 - size) * 8;
        return ((long)unsigned << shift) >> shift;
    }
}
