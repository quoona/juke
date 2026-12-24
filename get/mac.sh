#!/bin/sh
# Gets juke for a Mac and opens it. The same line updates juke later.
main() {
  set -e
  [ "$(uname -sm)" = "Darwin arm64" ] || { echo "juke needs a Mac with Apple Silicon, M1 or newer."; exit 1; }
  home="$HOME/Library/Application Support/juke"
  if pgrep -x juke > /dev/null; then echo "juke is open. Close it first, then paste the line again."; exit 1; fi
  new=$(mktemp -d)
  trap 'rm -rf "$new"' EXIT
  echo "Downloading juke, about 30 MB"
  curl -fsSL -o "$new/juke-mac.tar.gz" https://github.com/quoona/juke/releases/latest/download/juke-mac.tar.gz
  tar -xzf "$new/juke-mac.tar.gz" -C "$new"
  mkdir -p "$home/app" "$home/soloist" "$HOME/.local/bin"
  mv -f "$new/juke" "$home/app/juke"
  ln -sf "$home/app/juke" "$HOME/.local/bin/juke"
  case ":$PATH:" in
    *":$HOME/.local/bin:"*) echo "juke is installed. Later, type: juke" ;;
    *)
      grep -qs '# juke$' "$HOME/.zprofile" || printf '\nexport PATH="$HOME/.local/bin:$PATH" # juke\n' >> "$HOME/.zprofile"
      echo "juke is installed. Later, open a new terminal and type: juke" ;;
  esac
  rm -rf "$new"
  # The script comes in through a pipe, so juke has to get the terminal by its name.
  screen="/dev/$(ps -o tty= -p $$ | tr -d ' ')"
  if [ -z "$JUKE_QUIET" ] && [ -c "$screen" ]; then exec "$home/app/juke" < "$screen"; fi
}
main
