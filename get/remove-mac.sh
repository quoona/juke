#!/bin/sh
# Takes juke off a Mac, with its sign-in, its settings and the Soloist in its folder.
main() {
  home="$HOME/Library/Application Support/juke"
  if [ -x "$home/app/juke" ]; then "$home/app/juke" signout < /dev/null || { echo "Close juke first."; exit 1; }; fi
  rm -rf "$home"
  rm -f "$HOME/.local/bin/juke"
  if [ -f "$HOME/.zprofile" ]; then sed -i '' '/# juke$/d' "$HOME/.zprofile"; fi
  echo "juke is gone."
}
main
