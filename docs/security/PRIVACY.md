# Privacy

DualWave processes Windows playback audio locally. The reviewed app code has no
analytics service, account, automatic updater, or audio upload. Where the UI offers
a vendor link, opening it hands the URL to the default browser. Windows and your
browser have their own network and privacy settings.

If you run microphone calibration, DualWave captures microphone samples into
memory to estimate delay or EQ. The calibration code does not save a microphone
recording. Measurements and chosen settings can be stored locally.

DualWave stores preferences, endpoint identifiers, names you assign, tuning data,
and Windows default-device recovery state in your user profile. New profiles use
%AppData%\DualWave. Existing profiles can continue using %AppData%\AuraLink.
These files rely on Windows profile permissions. They are readable by the same
Windows user. Startup registration is optional and stored in the current-user registry.

Local logs can include device or exception details. Copy diagnostics and the
diagnostics command provide a limited report. The CLI may save that report inside
the profile. Review any diagnostic report before sharing. Logs and settings may
remain on the PC after uninstall.
