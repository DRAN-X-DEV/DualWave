# Search and distribution

## Google Search Console

1. Sign in to [Google Search Console](https://search.google.com/search-console/) with the maintainer account. Add the **URL prefix** property `https://dran-x-dev.github.io/DualWave/`, including HTTPS and the trailing slash.
2. Choose **HTML file** and download the verification file. Commit it unchanged at `docs/google…html` on `main`, using the actual filename Google provides. Alternatively, copy the exact verification meta tag into the head of `docs/index.html`.
3. Wait for Pages to deploy. Open the verification URL from Google's dialog while logged out and confirm that it returns the original file over HTTPS. Select **Verify**. Keep the file or meta tag in place for continued verification. [Google ownership verification](https://support.google.com/webmasters/answer/9008080?hl=en)
4. Submit `https://dran-x-dev.github.io/DualWave/sitemap.xml` under **Sitemaps**. Inspect the canonical homepage in **URL Inspection**, run **Test live URL**, and request indexing. Check the saved sitemap status and the indexed page after Google processes them. [Google sitemap guidance](https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap)
5. Use Search Console Performance to track impressions and clicks for queries such as “dual audio Windows 11,” “laptop speakers and Bluetooth speaker at the same time,” “multiple audio outputs Windows,” and “Bluetooth audio delay.” These are query targets, with no search-volume or ranking claims.

Pages serves this repository under `/DualWave/`. Crawlers read `/robots.txt` at the host root, which currently returns HTTP 404 and allows crawling. The project copy lives at `/DualWave/robots.txt`. Submit the sitemap directly in Search Console. If a future account-level Pages site or dedicated domain gives the maintainer control of the host root, add the sitemap directive to that host’s existing root robots file while preserving its rules. [Google robots.txt specification](https://developers.google.com/crawling/docs/robots-txt/robots-txt-spec)

The homepage describes a free source preview in SoftwareApplication JSON-LD. Google requires a genuine rating or review for its software app rich result. [Google software app requirements](https://developers.google.com/search/docs/appearance/structured-data/software-app)

## WinGet submission

The public release contains source. The Windows installer must pass [the public release gates](PUBLISHING.md) and the [Windows verification procedure](VERIFY_ON_WINDOWS.md) before creating a submission. Use the exact approved installer and its final SHA-256 from the public GitHub release. Confirm WinGet community eligibility for the release type before submitting.

| Manifest field | Expected value or evidence |
| --- | --- |
| Package identifier | Proposed `DRAN-X-DEV.DualWave`. Check the current catalog and open submissions for duplicates. |
| Name and publisher | `DualWave`. Confirm publisher and display name in Windows Installed Apps after installing the approved build. |
| License, URLs and tags | MIT, the project website, the repository license, GitHub Issues, and tags such as `audio-routing`, `bluetooth-audio`, and `dual-audio`. |
| PackageVersion and DisplayVersion | Use the approved release’s version without the Git tag’s leading `v`. Compare with the installer’s registered display version and record any difference. |
| Architecture, installer type and scope | `x64`, `inno`, `user`. Confirm against the approved executable and standard-user test. |
| InstallerUrl and InstallerSha256 | Use the exact HTTPS `browser_download_url` for `DualWave-Setup-x64.exe` from the approved public tag and its 64-digit SHA-256. |
| MinimumOSVersion | Use the minimum Windows 11 build qualified and supported for this package. |
| ProductCode and AppsAndFeaturesEntries | Capture the actual uninstall registry key, display name, publisher and version on the test VM. The current Inno AppId is `{A7E3B1B4-6D7A-4A2E-9C1B-2A7E5F6C8D90}`. Use the exact registered identifier. |

1. Download the exact installer without authentication and compare its hash against the approved `SHA256SUMS.txt`. Verify the signature if signed. Confirm the runtime and third-party notices ship as approved.
2. Run `wingetcreate new` with the versioned installer URL. Use the table to review the generated version, installer and default locale manifests. Save them locally without submitting. [Microsoft manifest guidance](https://learn.microsoft.com/windows/package-manager/package/manifest) · [WinGetCreate commands](https://github.com/microsoft/winget-create/blob/main/doc/new.md)
3. Run `winget validate <manifest-directory>`. In a clean Windows 11 VM or Windows Sandbox, test the manifest with the [WinGet SandboxTest script](https://learn.microsoft.com/windows/package-manager/package/repository). Confirm silent per-user installation and startup, upgrade, uninstall, and restoration of Windows audio defaults. Record the results alongside the exact version and installer hash.
4. After maintainer approval, submit the validated manifests to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). After acceptance, verify discovery with `winget show --id DRAN-X-DEV.DualWave --exact` and test installation from the public catalog. Add the install command to the site and README only after that check.

## External submission checklist

- [ ] Verify Search Console ownership and submit the sitemap. This can happen while the project is source-only.
- [ ] Optional source listing. Check for an existing SourceForge project, then review its GitHub import and open-source directory options. Keep GitHub as the official release source. SourceForge also offers mirrored downloads if the maintainer approves mirroring verified assets. [SourceForge project setup](https://sourceforge.net/create/)
- [ ] Record exact-candidate physical playback and acoustic timing, then complete isolated offline install, upgrade, rollback and uninstall. Approve the GitHub binary release and verify every public asset against its checksum.
- [ ] Validate and approve the WinGet pull request after binary release.
- [ ] Check for a duplicate AlternativeTo entry, then submit the Windows listing after users can try the release. Use the free, open-source license flag and an actual screenshot. [AlternativeTo submission FAQ](https://alternativeto.net/faq/#add-a-new-application)
- [ ] Consider FossHub for open-source software and MajorGeeks for Windows utility discovery. Share the official release URL, version, checksum and signing state. Approve mirrored distribution before any upload. [FossHub software suggestions](https://www.fosshub.com/signup.html) · [MajorGeeks file submissions](https://www.majorgeeks.com/content/page/aboutcontact_us.html)
- [ ] Review **Awesome Windows** for a Windows audio utility entry and **Awesome Free Apps** for its Windows or audio categories. Check current contribution criteria and prior submissions, and open one focused PR for each list that fits after binary publication. Suggested entry text is in [launch materials](LAUNCH_MATERIALS.md). [Awesome Windows](https://github.com/thechampagne/awesome-windows) · [Awesome Free Apps contribution guide](https://github.com/Axorax/awesome-free-apps/blob/main/contributing.md)
- [ ] Approve the release announcement and channel-specific launch copy. Check each community's current rules and obtain moderator permission where required. [Launch materials](LAUNCH_MATERIALS.md)
