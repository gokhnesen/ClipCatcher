using System;
using System.Collections.Generic;
using System.IO;

// Capture and snapshot selection run under Replay.gate. Only the output worker runs concurrently.
// Sealed blocks are immutable until the writer releases the snapshot.
internal sealed class History
{
    const int Size = 64 * 1024;
    readonly Queue<byte[]> blocks = new Queue<byte[]>();
    readonly Stack<byte[]> pool = new Stack<byte[]>();
    readonly int maxBlocks;
    byte[] tail;
    long first, position;
    bool exporting;

    public History(long maxBytes)
    {
        maxBlocks = (int)(maxBytes / Size) + 1;
    }
    public long First
    {
        get {
            return first;
        }
    }
    public void Truncate(long end)
    {
        if (exporting || end < first || end > position) throw new InvalidOperationException("Invalid replay boundary.");
        var keep = blocks.ToArray();
        blocks.Clear();
        int count = (int)((end - first + Size - 1) / Size);
        for (int i = 0; i < count; i++) blocks.Enqueue(keep[i]);
        tail = count == 0 ? null : keep[count - 1];
        position = end;
    }
    public void Append(byte[] input, int count)
    {
        int offset = 0;
        while (offset < count)
        {
            int at = (int)(position % Size);
            if (at == 0)
            {
                if (blocks.Count == maxBlocks)
                    Drop();
                tail = pool.Count == 0 ? new byte[Size] : pool.Pop();
                blocks.Enqueue(tail);
            }
            int part = Math.Min(count - offset, Size - at);
            Buffer.BlockCopy(input, offset, tail, at, part);
            offset += part;
            position += part;
        }
    }
    void Drop()
    {
        var retired = blocks.Dequeue();
        if (!exporting && pool.Count < 4)
            pool.Push(retired);
        first += Size;
    }
    public void Trim(long start)
    {
        while (blocks.Count > 1 && first + Size <= start)
            Drop();
    }
    public Action<Stream> Snapshot(long start, long end)
    {
        if (start < first || end > position || start >= end || exporting)
            throw new InvalidOperationException("Klip aralığı geçersiz.");
        var keep = blocks.ToArray();
        long origin = first;
        exporting = true;
        return output =>
        {
            long cursor = start - origin;
            while (cursor < end - origin)
            {
                int at = (int)(cursor % Size);
                int n = (int)Math.Min(Size - at, end - origin - cursor);
                output.Write(keep[(int)(cursor / Size)], at, n);
                cursor += n;
            }
        };
    }
    public void Release()
    {
        exporting = false;
    }
}
