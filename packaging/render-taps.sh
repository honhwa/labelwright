set -euo pipefail

version="$1"
checksums_file="$2"
output_directory="$3"
templates_directory="$(cd "$(dirname "$0")" && pwd)"

checksum_of() {
    local archive_name="$1"
    local checksum
    checksum="$(awk -v name="$archive_name" '{ file = $2; sub(/^\*/, "", file); if (file == name) print $1 }' "$checksums_file")"
    if [ -z "$checksum" ]; then
        echo "no checksum for $archive_name" >&2
        exit 1
    fi
    printf '%s' "$checksum"
}

render() {
    sed \
        -e "s|{{VERSION}}|$version|g" \
        -e "s|{{SHA256_WIN_X64}}|$(checksum_of "labelwright-$version-win-x64.zip")|g" \
        -e "s|{{SHA256_WIN_ARM64}}|$(checksum_of "labelwright-$version-win-arm64.zip")|g" \
        -e "s|{{SHA256_LINUX_X64}}|$(checksum_of "labelwright-$version-linux-x64.tar.gz")|g" \
        -e "s|{{SHA256_LINUX_ARM64}}|$(checksum_of "labelwright-$version-linux-arm64.tar.gz")|g" \
        -e "s|{{SHA256_OSX_X64}}|$(checksum_of "labelwright-$version-osx-x64.tar.gz")|g" \
        -e "s|{{SHA256_OSX_ARM64}}|$(checksum_of "labelwright-$version-osx-arm64.tar.gz")|g" \
        "$1" > "$2"
}

mkdir -p "$output_directory/scoop-bucket/bucket" "$output_directory/homebrew-tap/Formula"
render "$templates_directory/scoop-labelwright.json" "$output_directory/scoop-bucket/bucket/labelwright.json"
render "$templates_directory/homebrew-labelwright.rb" "$output_directory/homebrew-tap/Formula/labelwright.rb"
