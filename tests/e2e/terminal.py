# The install line as it is pasted into a terminal of a Mac: juke has to open, hear the keys and leave the terminal as it was.
import os, pty, re, select, sys, termios, time

pid, screen = pty.fork()
if pid == 0: os.execvp('sh', ['sh', '-c', 'cat install/mac.sh | sh; stty -a; echo the end'])
termios.tcsetwinsize(screen, (36, 124))
seen = b''


def wait(words, seconds):
    global seen
    end = time.time() + seconds
    # Only what changed is drawn, so gaps between words can be cursor moves.
    while words.replace(' ', '').encode() not in re.sub(rb'\x1b\[[0-9;?]*[ -/]*[@-~]|\s', b'', seen):
        if time.time() > end: sys.exit(f'"{words}" did not come: {seen[-1500:]}')
        if select.select([screen], [], [], 0.2)[0]:
            try: seen += os.read(screen, 65536)
            except OSError: time.sleep(0.1)


def say(keys):
    global seen
    seen = b''
    os.write(screen, keys)


wait('1 of 5', 60)
say(b'abc123')
time.sleep(1)
say(b'\r')
wait('this has 6', 5)
say(b'\x03')
wait('the end', 10)
assert b' -echo ' not in seen and b' -icanon ' not in seen, seen[-1500:]
print('juke in a terminal: ok')
