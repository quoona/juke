#!/bin/sh
# Gets juke for a Mac and opens it. The same line updates juke later.
main() {
  set -e
  [ "$(uname -sm)" = "Darwin arm64" ] || { echo "juke needs a Mac with Apple Silicon, M1 or newer."; exit 1; }
  home="$HOME/Library/Application Support/juke"
  bin="$HOME/.local/bin"
  if lsof "$home/app/juke" > /dev/null 2>&1; then echo "juke is open. Close it first, then paste the line again."; exit 1; fi
  new=$(mktemp -d)
  trap 'rm -rf "$new"' EXIT
  echo "Downloading juke, about 30 MB"
  curl -fsSL -o "$new/juke-mac.tar.gz" https://github.com/quoona/juke/releases/latest/download/juke-mac.tar.gz
  tar -xzf "$new/juke-mac.tar.gz" -C "$new"
  mkdir -p "$home/app" "$home/soloist" "$bin"
  mv -f "$new/juke" "$home/app/juke"
  later="Later, type:"
  case ":$PATH:" in
    *":$bin:"*) ;;
    *)
      grep -qs '# juke$' "$HOME/.zprofile" || printf '\nexport PATH="$HOME/.local/bin:$PATH" # juke\n' >> "$HOME/.zprofile"
      PATH="$bin:$PATH"
      later="Later, open a new terminal and type:" ;;
  esac
  # Another program with this name stays as it is, this one then goes by a second name.
  name=juke other=
  for found in "$bin/juke" "$(command -v juke)"; do
    if { [ -e "$found" ] || [ -L "$found" ]; } && ! [ "$found" -ef "$home/app/juke" ]; then name=juke-player other=$found; fi
  done
  ln -s "$home/app/juke" "$bin/$name" 2> /dev/null || [ "$bin/$name" -ef "$home/app/juke" ] || name="'$home/app/juke'"
  if [ -z "$other" ]; then echo "juke is installed. $later $name"
  else printf 'juke is installed. Another program here is already called juke:\n  %s\nIt stays as it is. %s %s\n' "$other" "$later" "$name"; fi
  rm -rf "$new"
  # The script comes in through a pipe, so juke has to get the terminal by its name.
  screen="/dev/$(ps -o tty= -p $$ | tr -d ' ')"
  if [ -z "$JUKE_QUIET" ] && [ -c "$screen" ]; then exec "$home/app/juke" < "$screen"; fi
}
main
