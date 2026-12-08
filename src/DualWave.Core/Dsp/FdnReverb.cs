namespace DualWave.Core.Dsp;

/// <summary>8-line feedback delay network with a Householder matrix and damped loops.</summary>
public sealed class FdnReverb
{
    private const int Lines = 8;
    private readonly int _sampleRate;
    private readonly float[][] _buffers;
    private readonly int[] _lengths;
    private readonly int[] _positions;
    private readonly double[] _feedback;
    private readonly double[] _dampState = new double[Lines];
    private readonly float[] _preDelay;
    private int _prePosition;
    private double _dampCoefficient;
    private bool _enabled;

    public FdnReverb(int sampleRate, int[]? lengthsAt48K = null, int maxPreDelayMs = 100)
    {
        _sampleRate = sampleRate;
        var source = lengthsAt48K is { Length: Lines } ? lengthsAt48K : [1423, 1783, 1973, 2099, 2557, 2879, 3221, 3803];
        _lengths = new int[Lines]; _buffers = new float[Lines][]; _positions = new int[Lines]; _feedback = new double[Lines];
        for (var i = 0; i < Lines; i++)
        {
            _lengths[i] = Math.Max(17, (int)Math.Round(source[i] * (double)sampleRate / 48_000));
            _buffers[i] = new float[_lengths[i]];
        }
        _preDelay = new float[Math.Max(1, sampleRate * maxPreDelayMs / 1000)];
        Configure(0.5, 20, 5000, true);
    }

    public void Configure(double rt60Seconds, double preDelayMs, double dampHz, bool enabled)
    {
        _enabled = enabled;
        var rt60 = Math.Max(.05, rt60Seconds);
        for (var i = 0; i < Lines; i++) _feedback[i] = Math.Pow(10, -3 * _lengths[i] / (_sampleRate * rt60));
        _dampCoefficient = 1 - Math.Exp(-2 * Math.PI * Math.Clamp(dampHz, 200, _sampleRate * .45) / _sampleRate);
        var pre = Math.Clamp((int)(preDelayMs * _sampleRate / 1000), 0, _preDelay.Length - 1);
        _prePosition = 0;
        Array.Clear(_preDelay);
        if (pre == 0) _prePosition = -1;
        else _prePosition = 0;
        _preDelayLength = pre;
        for (var i = 0; i < Lines; i++) { Array.Clear(_buffers[i]); _positions[i] = 0; _dampState[i] = 0; }
    }

    private int _preDelayLength;

    public void Reset()
    {
        for (var i = 0; i < Lines; i++) { Array.Clear(_buffers[i]); _positions[i] = 0; _dampState[i] = 0; }
        Array.Clear(_preDelay); _prePosition = 0;
    }

    public void Process(float input, out float wetLeft, out float wetRight)
    {
        wetLeft = wetRight = 0;
        if (!_enabled) return;
        var delayed = input;
        if (_preDelayLength > 0)
        {
            delayed = _preDelay[_prePosition];
            _preDelay[_prePosition] = input;
            if (++_prePosition >= _preDelayLength) _prePosition = 0;
        }

        Span<double> read = stackalloc double[Lines];
        double sum = 0;
        for (var i = 0; i < Lines; i++)
        {
            var position = _positions[i];
            read[i] = _buffers[i][position];
            sum += read[i];
        }
        var householder = 2.0 / Lines * sum;

        double left = 0, right = 0;
        for (var i = 0; i < Lines; i++)
        {
            var mixed = read[i] - householder;
            _dampState[i] += _dampCoefficient * (mixed - _dampState[i]);
            var sign = (i & 1) == 0 ? 1 : -1;
            var write = delayed * sign + _feedback[i] * _dampState[i];
            if (double.IsNaN(write) || double.IsInfinity(write)) write = 0;
            var position = _positions[i];
            _buffers[i][position] = (float)write;
            if (++position >= _lengths[i]) position = 0;
            _positions[i] = position;
            var tap = mixed * ((i & 2) == 0 ? 1 : -1);
            if ((i & 1) == 0) left += tap; else right += tap;
        }
        wetLeft = (float)(left * .5);
        wetRight = (float)(right * .5);
    }
}
