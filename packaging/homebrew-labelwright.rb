class Labelwright < Formula
  desc "Zero-dependency ZPL to PNG renderer for the command line"
  homepage "https://labelwright.xyz/"
  version "{{VERSION}}"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/yigitbozyaka/labelwright/releases/download/v{{VERSION}}/labelwright-{{VERSION}}-osx-arm64.tar.gz"
      sha256 "{{SHA256_OSX_ARM64}}"
    end
    on_intel do
      url "https://github.com/yigitbozyaka/labelwright/releases/download/v{{VERSION}}/labelwright-{{VERSION}}-osx-x64.tar.gz"
      sha256 "{{SHA256_OSX_X64}}"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/yigitbozyaka/labelwright/releases/download/v{{VERSION}}/labelwright-{{VERSION}}-linux-arm64.tar.gz"
      sha256 "{{SHA256_LINUX_ARM64}}"
    end
    on_intel do
      url "https://github.com/yigitbozyaka/labelwright/releases/download/v{{VERSION}}/labelwright-{{VERSION}}-linux-x64.tar.gz"
      sha256 "{{SHA256_LINUX_X64}}"
    end
  end

  def install
    bin.install "labelwright"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/labelwright --version")
  end
end
