#!/usr/bin/env bash
# Builds the packages of the command line in nucleo/pacotes: a .tar.gz and, on Linux, a .deb, with SHA256SUMS.
# Only builds: nothing is published from here. Run it from any folder, on the system that the package is for.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's/^version = "\(.*\)"$/\1/p' Cargo.toml | head -1)
target=$(rustc -vV | sed -n 's/^host: //p')
case "$target" in
  x86_64-unknown-linux-gnu) name=linux-x86_64 ;;
  aarch64-apple-darwin) name=mac-arm64 ;;
  *) echo "sem pacote para $target"; exit 1 ;;
esac
test -n "$version"
cargo build --release --locked -p boxbox-linha
program=target/release/boxbox-linha
rm -rf pacotes && mkdir -p pacotes
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# What goes with the program: the licence, the ones of each library that is really inside of it, and how to use it.
papers="$work/papeis"
mkdir -p "$papers/licencas"
cp ../LICENSE ../TERCEIROS.md pacote/LEIA-ME.txt "$papers/"
cargo tree -p boxbox-linha --locked -e normal --target "$target" --prefix none -f '{p}' | sed 's/ (.*//' | grep -v '^boxbox-' | sort -u > "$work/usadas"
test -s "$work/usadas"
while read -r library number; do
  number=${number#v}
  found=
  for f in "${CARGO_HOME:-$HOME/.cargo}"/registry/src/*/"$library-$number"/{LICENSE,LICENCE,COPYING,UNLICENSE,NOTICE,license}*; do
    if [ -f "$f" ]; then cp "$f" "$papers/licencas/$library-$number-$(basename "$f")"; found=1; fi
  done
  if [ -z "$found" ]; then echo "sem texto de licença no pacote: $library $number"; exit 1; fi
done < "$work/usadas"
# The standard library of Rust is inside too.
find "$(rustc --print sysroot)/share/doc" -maxdepth 3 -type f \( -name 'COPYRIGHT*' -o -name 'LICENSE*' \) 2>/dev/null | while read -r f; do
  cp "$f" "$papers/licencas/rust-$(basename "$f")"
done
ls "$papers/licencas"

folder="boxbox-linha-$version-$name"
mkdir "$work/$folder"
cp -R "$papers/." "$work/$folder/"
install -m 755 "$program" "$work/$folder/boxbox-linha"
if tar --version | grep -q GNU; then own=(--owner=0 --group=0 --numeric-owner --sort=name); else own=(--uid 0 --gid 0); fi
tar "${own[@]}" -czf "pacotes/$folder.tar.gz" -C "$work" "$folder"

if [ "$name" = linux-x86_64 ]; then
  # The oldest C library that has all that the program uses.
  libc=$(objdump -T "$program" | grep -o 'GLIBC_[0-9.]*' | sed 's/GLIBC_//' | sort -V | tail -1)
  test -n "$libc"
  deb="$work/deb"
  docs="$deb/usr/share/doc/boxbox-linha"
  mkdir -p "$deb/DEBIAN" "$deb/usr/bin" "$docs"
  install -m 755 "$program" "$deb/usr/bin/boxbox-linha"
  cp -R "$papers/." "$docs/"
  printf 'Box Box, https://github.com/Nozila/BoxBox\nCopyright (C) 2026 Nozila e quem contribuiu.\nLicense: GPL-3.0-only. The whole text is in LICENSE, and the ones of the libraries in licencas.\n' > "$docs/copyright"
  chmod -R u=rwX,go=rX "$deb"
  cat > "$deb/DEBIAN/control" <<CONTROL
Package: boxbox-linha
Version: $version
Section: utils
Priority: optional
Architecture: amd64
Maintainer: Nozila <Nozila@users.noreply.github.com>
Installed-Size: $(du -sk "$deb/usr" | cut -f1)
Depends: libc6 (>= $libc), libgcc-s1, systemd, at-spi2-core
Recommends: xdg-utils
Homepage: https://github.com/Nozila/BoxBox
Description: Box Box in the command line
 Does a request on the computer through what the programs describe to screen
 readers, and asks before what matters. It never reads terminals, passwords
 and banks. Test version, in Portuguese.
CONTROL
  dpkg-deb --build --root-owner-group "$deb" "pacotes/boxbox-linha_${version}_amd64.deb"
fi
cd pacotes
if command -v sha256sum > /dev/null; then sha256sum -- *.* > "$work/soma"; else shasum -a 256 -- *.* > "$work/soma"; fi
mv "$work/soma" SHA256SUMS
cat SHA256SUMS
