using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace Jtq.Input;

/// <summary>Splits a stream of UTF-8 JSON into its values, however the values are divided between reads.</summary>
internal sealed class JsonValueSplitter(Stream stream)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private byte[] _buffer = new byte[16 * 1024];
    private int _length;
    private int _position;
    private int? _valueStart;
    private bool _hasCheckedByteOrderMark;

    private JsonReaderState _state =
        new(new JsonReaderOptions { AllowMultipleValues = true, MaxDepth = JsonLimits.MaxDepth });

    private static ReadOnlySpan<byte> ByteOrderMark => [0xEF, 0xBB, 0xBF];

    /// <summary>Whether the stream has ended.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Reads what the stream has available, waiting when there is nothing yet.</summary>
    public async Task ReadStream()
    {
        MakeRoom();
        var count = await stream.ReadAsync(_buffer.AsMemory(_length));
        _length += count;
        HasEnded = count == 0;
    }

    /// <summary>Takes the text of the next value. Returns false when no complete value has been read.</summary>
    /// <exception cref="JsonException">The JSON is invalid.</exception>
    /// <exception cref="DecoderFallbackException">The value is not valid UTF-8.</exception>
    public bool TryTakeValue([NotNullWhen(true)] out string? value)
    {
        value = null;
        if (!TrySkipByteOrderMark()) return false;

        var reader = new Utf8JsonReader(_buffer.AsSpan(_position.._length), HasEnded, _state);
        while (value is null && reader.Read())
        {
            _valueStart ??= _position + (int)reader.TokenStartIndex;

            var isValueEnd = reader.CurrentDepth == 0 && reader.TokenType is not (JsonTokenType.StartObject or JsonTokenType.StartArray);
            if (isValueEnd)
            {
                value = Utf8.GetString(_buffer.AsSpan(_valueStart.Value..(_position + (int)reader.BytesConsumed)));
                _valueStart = null;
            }
        }

        // The next call resumes here, so nothing before an incomplete token is parsed twice.
        _position += (int)reader.BytesConsumed;
        _state = reader.CurrentState;
        return value is not null;
    }

    /// <summary>Drops the values already taken, and grows the buffer when an incomplete value fills it.</summary>
    private void MakeRoom()
    {
        var start = _valueStart ?? _position;
        _buffer.AsSpan(start.._length).CopyTo(_buffer);
        _length -= start;
        _position -= start;
        _valueStart -= start;

        if (_length == _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
    }

    /// <summary>Returns false when more input is needed to tell whether it starts with a byte order mark.</summary>
    private bool TrySkipByteOrderMark()
    {
        if (_hasCheckedByteOrderMark) return true;

        var start = _buffer.AsSpan(.._length);
        if (!HasEnded && start.Length < ByteOrderMark.Length && ByteOrderMark.StartsWith(start)) return false;

        if (start.StartsWith(ByteOrderMark))
        {
            _position = ByteOrderMark.Length;
        }

        _hasCheckedByteOrderMark = true;
        return true;
    }
}
