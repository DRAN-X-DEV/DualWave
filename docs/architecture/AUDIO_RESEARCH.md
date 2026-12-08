# DualWave audio engineering strategy

The intelligent-engine brief defines the feature and validation targets. The hybrid research brief governs algorithm selection: benchmark legally reusable modules first, implement independently where existing code is unsuitable, and integrate only where the result improves the measured pipeline.

| Order | Deliverable | Evidence required |
|---|---|---|
| 1 | Stable playback, device recovery and clock correction | Drift and buffer simulation, endpoint timing logs and long playback on physical devices |
| 2 | Transparent reference and predictable volume | Unity and mute tests, Windows endpoint round trips, clipping and headroom measurements |
| 3 | Per-speaker calibration and profiles | Repeatable relative arrival, polarity and response measurements with uncertainty. Store hardware capability only when supported by evidence. |
| 4 | Optional adaptive EQ, crossovers, dynamics, spatial rendering and bass | Module bypass tests, response and distortion measurements, true-peak reference vectors where applicable, measured latency and resource cost |
| 5 | Pure, Studio, Cinema, Music, Gaming, Deep Bass, Night, Intelligent and Custom | Expose only profiles with validated behavior on the available route. Check preset transitions and level-matched blind listening. |

Keep one offline engine and choose capture and render capabilities at runtime. The intended signal path is capture → stereo DSP → per-speaker gain and EQ → peak protection → alignment delay → clock-adaptive render. Windows-direct Bluetooth is outside the controlled render path. It cannot receive independent DSP, delay, or test bursts through endpoint loopback alone.

## Commercial research tracks

| Track | Principle to evaluate | Boundary |
|---|---|---|
| Dolby Atmos and Dolby Audio, DTS:X and Sound Unbound, Sony 360 Reality Audio | Separate content representation from rendering. Use layout-aware rendering only when valid spatial information exists. | Stereo loopback does not supply object metadata. |
| Apple Spatial Audio, THX Spatial Audio, Sennheiser AMBEO | Evaluate spatial cues, downmix compatibility, and speaker versus headphone rendering separately. | These are research tracks. Avoid inferring proprietary filters or treating headphone HRTFs as loudspeaker correction. |
| Dirac Live | Measure time and magnitude response, use multiple measurements, and compare correction against a flat reference. | Impulse timing alone cannot establish phase alignment. Limit inversion near room nulls and account for FIR latency. [Public technology overview](https://www.dirac.com/about-us/technology) |
| Waves MaxxAudio and studio DSP | Evaluate harmonic bass, dialogue gains, stereo-linked dynamics, gain staging and loudness-matched bypass. | Validate small-speaker distortion and headroom before increasing gain. |

## Open-source comparison matrix

This is a shortlist. A candidate needs source and license review at a pinned revision, including transitive code and datasets, before adoption.

| Candidates | Candidate use | Selection or benchmark gate |
|---|---|---|
| NAudio | Windows endpoint and WASAPI interop | Retain the existing integration and license registration. Compare any replacement against endpoint recovery, device formats and callback timing. |
| CamillaDSP, Equalizer APO, EasyEffects, JamesDSP | Reference implementations for processing graphs, EQ, dynamics and filtering | Study source and behavior independently. CamillaDSP is GPL-3.0. Its documented asynchronous sinc and polynomial resampling options make a useful comparison. [CamillaDSP source and documentation](https://github.com/HEnquist/camilladsp) |
| SpeexDSP, libsoxr, Rubato | Sample-rate conversion and variable-ratio clock correction | Compare against the existing sinc resampler under fixed ratios and drifting clocks. Measure passband, alias energy, latency, CPU and buffering. Include native binary or runtime footprint. |
| AutoEq | Target curves and constrained parametric EQ | Review dataset and code terms separately. Speaker correction needs its own measurements. |
| JUCE DSP | Filters, dynamics and convolution reference | Compare individual algorithms. Review framework terms and footprint before considering reuse. |
| libebur128 | Loudness and true-peak measurement candidate | Compare against published reference vectors before using results for optional matching. Keep measurement distinct from gain control. |
| PFFFT, KissFFT | FFT kernels for calibration and convolution | Benchmark the actual transform sizes against the existing managed FFT. Include startup, memory, and interop cost. |
| libmysofa, Resonance Audio | SOFA handling and spatial rendering references | Evaluate only for a specified rendering mode. Check each HRTF dataset separately. |

No external source, binary, or dataset was added for the first implementation. The shipped dependency register remains in [third-party notices](../security/THIRD_PARTY_NOTICES.md).

## Adoption criteria

Compare one processing change at a time with matched output loudness and a transparent reference. Record sample rates, clock offsets, formats, peaks, clipping, delay, drift, underruns, CPU, allocation, and package size. For acoustic changes, record device IDs, placement and repeatability, and run blind listening after objective checks. Treat release readiness as contingent on hardware measurements. Keep unmeasured device capabilities unknown.

The first implementation hardens the stereo sample-peak limiter against non-finite samples at its input. This is a containment check at the output stage. It does not measure intersample peaks or repair an upstream processor that has already entered an invalid state.
