using System.Text;

namespace NERP.Desktop.Core.Services;

/// <summary>
/// Captures rapid keystroke bursts from USB HID keyboard-wedge barcode scanners (&lt; MaxInterKeyMs)
/// terminated by Enter, distinguishing hardware scans from normal manual keyboard typing.
/// </summary>
public sealed class BarcodeScannerBuffer
{
    private readonly StringBuilder _buffer = new();
    private readonly int _maxInterKeyMs;
    private readonly int _minLength;
    private DateTimeOffset _lastKeyUtc = DateTimeOffset.MinValue;

    public BarcodeScannerBuffer(int maxInterKeyMs = 80, int minLength = 4)
    {
        _maxInterKeyMs = maxInterKeyMs;
        _minLength = minLength;
    }

    public event EventHandler<string>? BarcodeScanned;

    public bool ProcessKey(char keyChar, bool isEnter, DateTimeOffset nowUtc)
    {
        if (isEnter)
        {
            if (_buffer.Length >= _minLength && (nowUtc - _lastKeyUtc).TotalMilliseconds <= _maxInterKeyMs * 2)
            {
                var scanned = _buffer.ToString().Trim();
                _buffer.Clear();
                if (!string.IsNullOrEmpty(scanned))
                {
                    BarcodeScanned?.Invoke(this, scanned);
                    return true;
                }
            }

            _buffer.Clear();
            return false;
        }

        if (char.IsControl(keyChar))
            return false;

        if (_buffer.Length > 0 && (nowUtc - _lastKeyUtc).TotalMilliseconds > _maxInterKeyMs)
        {
            _buffer.Clear();
        }

        _buffer.Append(keyChar);
        _lastKeyUtc = nowUtc;
        return false;
    }

    public void Reset() => _buffer.Clear();
}
