# The install line as it is pasted into a terminal of a Mac: juke has to open, hear the keys and leave the terminal as it was.
import os, pty, re, select, subprocess, sys, termios, time

pid, screen = pty.fork()
if pid == 0: os.execvp('sh', ['sh', '-c', 'cat install/mac.sh | sh; stty -a; echo the end'])
termios.tcsetwinsize(screen, (36, 124))
seen = b''


def wait(seconds, *words): # One of these.
    global seen
    end = time.time() + seconds
    # Only what changed is drawn, so gaps between words can be cursor moves.
    while True:
        plain = re.sub(rb'\x1b\[[0-9;?]*[ -/]*[@-~]|\s', b'', seen)
        for one in words:
            if one.replace(' ', '').encode() in plain: return one
        if time.time() > end: sys.exit(f'{words} did not come: {seen[-1500:]}')
        if select.select([screen], [], [], 0.2)[0]:
            try: seen += os.read(screen, 65536)
            except OSError: time.sleep(0.1)


def say(keys):
    global seen
    seen = b''
    os.write(screen, keys)


# Only what changed is sent, so a letter that was there before is missing: these words come whole.
page = wait(60, 'Two small things', 'Three small things', '1 of 5')
if page != '1 of 5': say(b'\r')
if page == 'Two small things': wait(5, 'Get a key for the player')
else: # Up to v0.3.1 the app at Spotify comes first.
    if page != '1 of 5': wait(5, 'tick the box, then click Save')
    say(b'abc123')
    time.sleep(1)
    say(b'\r')
    wait(5, 'this has 6')
again = subprocess.run('JUKE_QUIET=1 sh < install/mac.sh', shell=True, capture_output=True, text=True).stdout
assert 'juke is open' in again, again
say(b'\x03')
wait(10, 'the end')
assert b' -echo ' not in seen and b' -icanon ' not in seen, seen[-1500:]
print('juke in a terminal: ok')
