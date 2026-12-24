using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>
    /// The parts of an OpenTTD savegame or scenario file we take anything from. The format is a
    /// list of named chunks; since OpenTTD 13 the table chunks say themselves what each of their
    /// values is called, so they can be read by name.
    /// </summary>
    internal sealed class OpenTtdFile
    {
        private const int LargestUnpacked = 128 * 1024 * 1024;
        /// <summary>The first version of the format whose tables name their values.</summary>
        private const int FirstNamedTables = 295;

        /// <summary>The plain chunks, such as the map's, by name.</summary>
        public readonly Dictionary<string, byte[]> Raw = new Dictionary<string, byte[]>();
        /// <summary>The tables: each record by its number, as named values.</summary>
        public readonly Dictionary<string, SortedDictionary<int, Dictionary<string, object>>> Tables =
            new Dictionary<string, SortedDictionary<int, Dictionary<string, object>>>();

        private byte[] data;
        private int at;

        private sealed class Field
        {
            public int Type;
            public string Name;
            public List<Field> Parts;
        }

        /// <exception cref="InvalidDataException">The file cannot be read; the message says why.</exception>
        public static OpenTtdFile Read(byte[] file)
        {
            if (file == null || file.Length < 8) throw new InvalidDataException("That is not an OpenTTD file.");
            var tag = Encoding.ASCII.GetString(file, 0, 4);
            if (tag != "OTTX" && tag != "OTTZ" && tag != "OTTN")
            {
                throw new InvalidDataException(tag == "OTTD" ? "That save is packed in a way only old versions of OpenTTD used." : "That is not an OpenTTD file.");
            }
            if ((file[4] << 8 | file[5]) < FirstNamedTables)
            {
                throw new InvalidDataException("That file is from before OpenTTD 13. Load it in a current OpenTTD, save it again and try that.");
            }

            var packed = new byte[file.Length - 8];
            Array.Copy(file, 8, packed, 0, packed.Length);
            var read = new OpenTtdFile();
            try
            {
                read.data = tag == "OTTX" ? XzDecoder.Unpack(packed, LargestUnpacked) : tag == "OTTZ" ? Inflate(packed) : packed;
                read.Chunks();
            }
            catch (Exception error) when (error is IndexOutOfRangeException || error is ArgumentException || error is OverflowException)
            {
                throw new InvalidDataException("That file is damaged.", error);
            }
            return read;
        }

        /// <summary>zlib data: two bytes of header before what DeflateStream understands.</summary>
        private static byte[] Inflate(byte[] packed)
        {
            using (var zip = new DeflateStream(new MemoryStream(packed, 2, packed.Length - 2), CompressionMode.Decompress))
            using (var result = new MemoryStream())
            {
                var buffer = new byte[81920];
                int read;
                while ((read = zip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (result.Length + read > LargestUnpacked) throw new InvalidDataException("That file unpacks to more than is allowed.");
                    result.Write(buffer, 0, read);
                }
                return result.ToArray();
            }
        }

        private void Chunks()
        {
            while (at + 4 <= data.Length)
            {
                var name = Encoding.ASCII.GetString(data, at, 4);
                at += 4;
                if (name == "\0\0\0\0") return;
                int type = data[at++];
                int kind = type & 15;
                if (kind == 0)
                {
                    // A plain chunk: its length, the highest bits of which are in the type.
                    int length = (type >> 4) << 24 | data[at] << 16 | data[at + 1] << 8 | data[at + 2];
                    at += 3;
                    var content = new byte[length];
                    Array.Copy(data, at, content, 0, length);
                    at += length;
                    Raw[name] = content;
                }
                else if (kind <= 4) Records(name, sparse: kind == 2 || kind == 4, table: kind >= 3);
                else throw new InvalidDataException("That file has a part of an unknown kind.");
            }
        }

        private void Records(string name, bool sparse, bool table)
        {
            List<Field> header = null;
            if (table)
            {
                int size = Count() - 1;
                int after = at + size;
                header = Header(0);
                at = after;
                Tables[name] = new SortedDictionary<int, Dictionary<string, object>>();
            }
            for (int number = 0; ; number++)
            {
                int size = Count() - 1;
                if (size < 0) return;
                int after = checked(at + size);
                if (after > data.Length) throw new InvalidDataException("That file is damaged.");
                // Numbers nothing uses have no content.
                if (table && size > 0)
                {
                    int id = sparse ? Count() : number;
                    Tables[name][id] = Record(header);
                }
                at = after;
            }
        }

        private List<Field> Header(int depth)
        {
            if (depth > 8) throw new InvalidDataException("That file is damaged.");
            var fields = new List<Field>();
            while (data[at] != 0)
            {
                var field = new Field { Type = data[at++] };
                field.Name = Text();
                fields.Add(field);
                if (fields.Count > 1000) throw new InvalidDataException("That file is damaged.");
            }
            at++;
            // The parts of each structure follow, in order.
            foreach (var field in fields)
            {
                if ((field.Type & 15) == 11) field.Parts = Header(depth + 1);
            }
            return fields;
        }

        private Dictionary<string, object> Record(List<Field> header)
        {
            var record = new Dictionary<string, object>();
            foreach (var field in header)
            {
                int type = field.Type & 15;
                bool many = (field.Type & 16) != 0;
                if (type == 10) record[field.Name] = Text();
                else if (!many) record[field.Name] = Value(type, field);
                else
                {
                    int count = Count();
                    if (count < 0 || count > data.Length - at) throw new InvalidDataException("That file is damaged.");
                    var list = new List<object>();
                    for (int i = 0; i < count; i++) list.Add(Value(type, field));
                    record[field.Name] = list;
                }
            }
            return record;
        }

        /// <summary>One value. Numbers come as long, the highest byte first.</summary>
        private object Value(int type, Field field)
        {
            int size;
            switch (type)
            {
                case 1:
                case 2: size = 1; break;
                case 3:
                case 4:
                case 9: size = 2; break;
                case 5:
                case 6: size = 4; break;
                case 7:
                case 8: size = 8; break;
                case 11: return Record(field.Parts);
                default: throw new InvalidDataException("That file has a value of an unknown kind.");
            }
            long value = 0;
            for (int i = 0; i < size; i++) value = value << 8 | data[at++];
            bool signed = type == 1 || type == 3 || type == 5;
            if (signed && size < 8 && (value & 1L << (size * 8 - 1)) != 0) value -= 1L << (size * 8);
            return value;
        }

        /// <summary>A count in one to five bytes; the top bits of the first say how many.</summary>
        private int Count()
        {
            int first = data[at++];
            int more = first < 0x80 ? 0 : first < 0xC0 ? 1 : first < 0xE0 ? 2 : first < 0xF0 ? 3 : 4;
            long value = more == 4 ? 0 : first & (0xFF >> (more == 0 ? 0 : more + 1));
            for (int i = 0; i < more; i++) value = value << 8 | data[at++];
            if (value > int.MaxValue) throw new InvalidDataException("That file is damaged.");
            return (int)value;
        }

        private string Text()
        {
            int length = Count();
            if (length < 0 || length > data.Length - at) throw new InvalidDataException("That file is damaged.");
            var text = Encoding.UTF8.GetString(data, at, length);
            at += length;
            return text;
        }
    }
}
