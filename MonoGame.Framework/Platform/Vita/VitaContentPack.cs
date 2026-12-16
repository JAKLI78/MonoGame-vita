// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Microsoft.Xna.Framework
{
    /// <summary>
    /// Title files packed into one uncompressed ("stored") zip, read in place: thousands of small
    /// files are slow to install or copy to the Vita, one large file isn't. Only the central
    /// directory is read up front; each opened entry is a seekable window on its own FileStream.
    /// </summary>
    internal sealed class VitaContentPack
    {
        private const uint EndOfCentralDirectorySignature = 0x06054b50;
        private const uint CentralHeaderSignature = 0x02014b50;
        private const uint LocalHeaderSignature = 0x04034b50;
        private const int LocalHeaderSize = 30;

        private readonly string _path;
        // Entry name -> offset of its local header; the data offset is resolved on first open
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        private sealed class Entry
        {
            public long HeaderOffset;
            public long DataOffset = -1;
            public long Length;
        }

        public VitaContentPack(string path)
        {
            _path = path;
            using (var file = File.OpenRead(path))
            using (var reader = new BinaryReader(file))
            {
                // The end-of-central-directory record is the last 22 bytes when there's no comment
                file.Seek(-22, SeekOrigin.End);
                if (reader.ReadUInt32() != EndOfCentralDirectorySignature)
                    throw new InvalidDataException(path + ": not a zip without comment");
                file.Seek(6, SeekOrigin.Current);
                int count = reader.ReadUInt16();
                reader.ReadUInt32(); // central directory size
                file.Seek(reader.ReadUInt32(), SeekOrigin.Begin);

                for (int i = 0; i < count; i++)
                {
                    if (reader.ReadUInt32() != CentralHeaderSignature)
                        throw new InvalidDataException(path + ": bad central directory");
                    file.Seek(6, SeekOrigin.Current);
                    int method = reader.ReadUInt16();
                    file.Seek(8, SeekOrigin.Current);
                    uint compressedSize = reader.ReadUInt32();
                    reader.ReadUInt32(); // uncompressed size
                    int nameLength = reader.ReadUInt16();
                    int extraLength = reader.ReadUInt16();
                    int commentLength = reader.ReadUInt16();
                    file.Seek(8, SeekOrigin.Current);
                    uint headerOffset = reader.ReadUInt32();
                    string name = Encoding.UTF8.GetString(reader.ReadBytes(nameLength));
                    file.Seek(extraLength + commentLength, SeekOrigin.Current);

                    if (name.EndsWith("/"))
                        continue;
                    if (method != 0)
                        throw new InvalidDataException($"{path}: {name} is compressed; pack with zip -0");
                    _entries[name] = new Entry { HeaderOffset = headerOffset, Length = compressedSize };
                }
            }
        }

        public int Count => _entries.Count;

        /// <summary>The entry as a read-only seekable stream, or null if the pack doesn't have it.</summary>
        public Stream Open(string name)
        {
            if (!_entries.TryGetValue(name.Replace('\\', '/'), out var entry))
                return null;
            var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                long dataOffset = entry.DataOffset;
                if (dataOffset < 0)
                {
                    // The local header's name and extra lengths can differ from the central copy
                    var header = new byte[LocalHeaderSize];
                    file.Seek(entry.HeaderOffset, SeekOrigin.Begin);
                    file.ReadExactly(header);
                    if (BitConverter.ToUInt32(header, 0) != LocalHeaderSignature)
                        throw new InvalidDataException($"{_path}: bad local header for {name}");
                    dataOffset = entry.HeaderOffset + LocalHeaderSize + BitConverter.ToUInt16(header, 26) + BitConverter.ToUInt16(header, 28);
                    entry.DataOffset = dataOffset;
                }
                return new EntryStream(file, dataOffset, entry.Length);
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        private sealed class EntryStream : Stream
        {
            private readonly FileStream _file;
            private readonly long _start;
            private readonly long _length;
            private long _position;

            public EntryStream(FileStream file, long start, long length)
            {
                _file = file;
                _start = start;
                _length = length;
                _file.Seek(start, SeekOrigin.Begin);
            }

            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length => _length;

            public override long Position
            {
                get => _position;
                set => Seek(value, SeekOrigin.Begin);
            }

            public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

            public override int Read(Span<byte> buffer)
            {
                long remaining = _length - _position;
                if (remaining <= 0)
                    return 0;
                if (buffer.Length > remaining)
                    buffer = buffer.Slice(0, (int)remaining);
                int read = _file.Read(buffer);
                _position += read;
                return read;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                long target = origin == SeekOrigin.Begin ? offset : origin == SeekOrigin.Current ? _position + offset : _length + offset;
                if (target < 0)
                    throw new IOException("Seek before the start of the entry");
                _position = target;
                _file.Seek(_start + target, SeekOrigin.Begin);
                return target;
            }

            public override void Flush()
            {
            }

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    _file.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
