"""No GPIO. PC-side interactive substitute for the future Raspberry Pi controller.

Run: python Controller/mock_server.py
Then press F2 in the game. Console commands: m / c / x y / neutral / quit.
"""
from __future__ import annotations

import argparse
import json
import math
import queue
import selectors
import socket
import threading
import time


def console(commands: queue.Queue[str]) -> None:
    while True:
        try:
            commands.put(input().strip())
        except EOFError:
            return


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", default=8765, type=int)
    args = parser.parse_args()
    commands: queue.Queue[str] = queue.Queue()
    threading.Thread(target=console, args=(commands,), daemon=True).start()
    selector = selectors.DefaultSelector()
    listener = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    listener.bind((args.host, args.port))
    listener.listen(1)
    listener.setblocking(False)
    selector.register(listener, selectors.EVENT_READ)
    client = None
    rx = bytearray()
    tx = bytearray()
    x = y = 0.0
    missile_event = camera_event = seq = 0
    next_send = 0.0
    previous_feedback = None
    last_state = 0.0
    print(f"MOCK listening on {args.host}:{args.port}; press F2 in the game.")
    print("m: missile | c: camera | x y: axes (-1..1) | neutral | quit")

    def close_client() -> None:
        nonlocal client, previous_feedback, x, y, last_state
        if client is not None:
            selector.unregister(client)
            client.close()
        client = None
        rx.clear()
        tx.clear()
        x = y = 0.0
        previous_feedback = None
        last_state = 0.0
        print("MOCK outputs safe: red=OFF green=OFF buzzer=OFF")

    try:
        while True:
            while not commands.empty():
                command = commands.get_nowait()
                if command == "quit":
                    return
                if command == "m":
                    missile_event += 1
                elif command == "c":
                    camera_event += 1
                elif command == "neutral":
                    x = y = 0.0
                else:
                    try:
                        values = [float(value) for value in command.split()]
                        if len(values) != 2 or not all(math.isfinite(v) for v in values):
                            raise ValueError
                        x, y = (max(-1.0, min(1.0, v)) for v in values)
                    except ValueError:
                        print("Use m, c, neutral, quit, or two numbers such as 0.3 -0.2")
            for key, _ in selector.select(0.01):
                if key.fileobj is listener:
                    connection, address = listener.accept()
                    if client is not None:
                        connection.close()
                        continue
                    client = connection
                    client.setblocking(False)
                    selector.register(client, selectors.EVENT_READ)
                    seq = 0
                    next_send = 0.0
                    print(f"Game connected: {address}")
                else:
                    try:
                        data = client.recv(4096)
                        if not data:
                            close_client()
                            continue
                        rx.extend(data)
                        if len(rx) > 8192:
                            close_client()
                            continue
                        while b"\n" in rx:
                            line, _, remaining = rx.partition(b"\n")
                            rx[:] = remaining
                            state = json.loads(line)
                            if state.get("type") != "state":
                                continue
                            last_state = time.monotonic()
                            playing = state.get("game_state") == "PLAYING"
                            warning = playing and bool(state.get("warning"))
                            locked = playing and bool(state.get("target_locked"))
                            feedback = ("BLINK" if warning else "OFF", "ON" if locked and not warning else "OFF", "WARNING" if warning else "OFF")
                            if feedback != previous_feedback:
                                print("MOCK red=%s green=%s buzzer=%s" % feedback)
                                previous_feedback = feedback
                    except (OSError, ValueError):
                        close_client()
            if client is None:
                continue
            current = time.monotonic()
            if current - last_state > 0.5 and previous_feedback not in (None, ("OFF", "OFF", "OFF")):
                previous_feedback = ("OFF", "OFF", "OFF")
                print("MOCK state timeout: red=OFF green=OFF buzzer=OFF")
            if current >= next_send and not tx:
                packet = dict(type="input", seq=seq, x=x, y=y, missile_event=missile_event, camera_event=camera_event)
                tx.extend((json.dumps(packet) + "\n").encode("utf-8"))
                seq += 1
                next_send = current + 1.0 / 30.0
            if tx:
                try:
                    sent = client.send(tx)
                    del tx[:sent]
                except BlockingIOError:
                    pass
                except OSError:
                    close_client()
    except KeyboardInterrupt:
        pass
    finally:
        close_client()
        selector.unregister(listener)
        listener.close()
        selector.close()


if __name__ == "__main__":
    main()

