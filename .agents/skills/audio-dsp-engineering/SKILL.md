---
name: audio-dsp-engineering
description: Implement and maintain DualWave's stereo DSP, filters, resampling, dynamics, presets, calibration and latency accounting. Use when changing signal processing in DualWave.Core/Dsp, Sync, Resampling or Engine.
---

# Audio DSP Engineering

## Project constraints

Core DSP is portable .NET 8 code under `src/DualWave.Core`. Audio is commonly processed as interleaved stereo `float` samples in blocks. Inspect the caller and data contract before assuming channel layout, normalized range, sample rate or in-place processing is safe.

## DSP change workflow

1. State the signal-flow location, units, channel mapping, sample-rate assumptions, and whether the operation adds latency or state.
2. Keep processing deterministic and allocation-free per block. Precompute coefficients and tables when parameters change, not in the sample loop.
3. Smooth gain/cutoff/mix changes to avoid clicks. Define reset behavior for discontinuities, silence, format changes and device recovery.
4. Check headroom, denormals, clipping, NaN/Infinity propagation, mono fold-down and left/right symmetry where applicable.
5. If a processor buffers samples, expose its latency and include it in routing/calibration/A-V compensation. Do not silently change preset loudness or delay.
6. Add tests with analytically understandable signals: impulse, sine, silence, step, stereo-isolation and boundary values. Use tolerance justified by floating-point behavior.

## Review checklist

- Is the coefficient stable at supported sample rates and parameter extremes?
- Is the algorithm causal and bounded in CPU/memory per frame?
- Are state updates race-free relative to the audio thread?
- Does bypass preserve a meaningful level-matched comparison?
- Are configuration/version defaults backward compatible?

## References

- [WASAPI overview](https://learn.microsoft.com/windows/win32/coreaudio/wasapi)
- [NAudio formats and WASAPI wrapper docs](https://github.com/naudio/NAudio/tree/v2.2.1/Docs)
- [Microsoft .NET diagnostics](https://learn.microsoft.com/dotnet/core/diagnostics/)
