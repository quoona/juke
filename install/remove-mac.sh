#!/bin/sh
# Takes juke off a Mac, with its sign-in, its settings and the Soloist in its folder.
main() {
  home="$HOME/Library/Application Support/juke"
  if [ -x "$home/app/juke" ]; then "$home/app/juke" signout < /dev/null || { echo "Close juke first."; exit 1; }; fi
  # By name: another program called juke may have the command, or keep its things in the same folder.
  for name in juke juke-player; do
    if [ "$(readlink "$HOME/.local/bin/$name")" = "$home/app/juke" ]; then rm -f "$HOME/.local/bin/$name"; fi
  done
  rm -rf "$home/app/juke" "$home/app/new-juke" "$home/app/"*.old "$home/soloist" "$home/data/soloist" "$home/data/settings.json"* "$home/data/signin.bin"* "$home/data/open.lock" "$home/.DS_Store"
  rmdir "$home/app" "$home/data" "$home" 2> /dev/null
  if [ -f "$HOME/.zprofile" ]; then sed -i '' '/# juke$/d' "$HOME/.zprofile"; fi
  echo "juke is gone."
}
main
