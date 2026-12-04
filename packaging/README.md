# Packaging

Everything here is used by `.github/workflows/release.yml`, which runs when a tag `vX.Y.Z` is pushed. The workflow packs the NuGet packages, builds the native binaries, creates the GitHub release and updates the package managers. The NuGet push uses Trusted Publishing and runs only for tag pushes on `yigitbozyaka/labelwright`. The winget and tap steps are skipped when their secret is missing, and prerelease tags (`vX.Y.Z-rc.1`) skip winget, Scoop and Homebrew.

## One-time setup

Repository secrets (Settings, Secrets and variables, Actions):

| Secret | Used for |
|---|---|
| `WINGET_TOKEN` | classic personal access token with `public_repo`, for the winget-pkgs pull request |
| `TAP_TOKEN` | personal access token with write access to the two tap repositories below |

On nuget.org, add a Trusted Publishing policy for owner `yigitbozyaka`, repository `yigitbozyaka/labelwright`, workflow file `release.yml`, no environment, covering `Labelwright` and `Labelwright.Cli`. No NuGet secret is needed.

Create two empty public repositories under the same account:

- `yigitbozyaka/scoop-bucket`, with a default branch (add a README so the branch exists)
- `yigitbozyaka/homebrew-tap`, with a default branch

Fork `microsoft/winget-pkgs` to the same account. `winget-releaser` opens its pull requests from that fork.

## First winget submission

`winget-releaser` only updates a package that already exists in winget-pkgs, so the first version is submitted by hand after the first release exists:

```
pwsh packaging/fill-winget.ps1 -Version 1.0.0
wingetcreate submit packaging/winget/out/1.0.0
```

`fill-winget.ps1` downloads the checksums of the release with the GitHub CLI and renders the three manifests in `packaging/winget/` (schema 1.9.0) into `packaging/winget/out/<version>`. `komac` works as well:

```
komac new YigitBozyaka.Labelwright --version 1.0.0 --urls <win-x64 zip url> <win-arm64 zip url> --submit
```

Later releases are submitted by the workflow.

## Scoop and Homebrew

`render-taps.sh` fills `scoop-labelwright.json` and `homebrew-labelwright.rb` from the release checksums and the workflow pushes them to `bucket/labelwright.json` in the bucket and `Formula/labelwright.rb` in the tap. To render them locally:

```
bash packaging/render-taps.sh 1.0.0 labelwright-1.0.0-checksums.txt rendered
```

The Scoop manifest also has `checkver` and `autoupdate`, so the bucket can be kept current by Scoop's own excavator workflow instead.

## Archive layout

`labelwright-<version>-<rid>.zip` (Windows) and `.tar.gz` (others) contain `labelwright` or `labelwright.exe` at the top level, plus `LICENSE` and `THIRD-PARTY-NOTICES`. `labelwright-<version>-checksums.txt` lists the SHA256 of every archive in `sha256sum` format.
