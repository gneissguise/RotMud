#!/usr/bin/env python3
"""Parallel play driver for the original ROT 1.4 engine and the RotMud port.

The driver speaks telnet to the C engine and WebSocket to the port, runs the
same scenario step file against both, keeps a transcript per engine, and writes
a comparison report. It is an on-demand comparison tool, not a test gate.

Usage:
    python3 tools/parity/driver.py --check --scenario tools/parity/scenario.steps
    python3 tools/parity/driver.py run --scenario ... --original 127.0.0.1:4001 \
        --port ws://127.0.0.1:5000/ws --out artifacts/parity/run

The run mode returns 0 when every deterministic capture matches and every fact
agrees, 1 when a capture or fact differs, 2 when the run itself could not finish,
and 3 when the scenario is malformed.
"""

from __future__ import annotations

import argparse
import difflib
import json
import os
import queue
import re
import shlex
import socket
import sqlite3
import subprocess
import sys
import threading
import time
from collections import Counter
from dataclasses import dataclass, field
from pathlib import Path
from typing import Callable, Iterable, Sequence

ANSI_ESCAPE = r"(?:\x1b\[[0-9;?]*[A-Za-z])*"
PROMPT = re.compile(
    r"<" + ANSI_ESCAPE + r"(-?\d+)hp\s+" + ANSI_ESCAPE + r"(\d+)m\s+"
    + ANSI_ESCAPE + r"(\d+)mv" + ANSI_ESCAPE + r"> ?"
)
NAME_PROMPT = re.compile(r"(?:By what name do you wish to be known|What name do you wish to use)[^\r\n]*\?[ \t]*")
CONFIRM_NAME = re.compile(r"Did I get that right[^\r\n]*\?[ \t]*")
PASSWORD = re.compile(r"Password:[ \t]*")
NEW_PASSWORD = re.compile(r"Give me a password for [^\r\n:]+:[ \t]*")
RETYPE = re.compile(r"(?:Please )?retype password:[ \t]*", re.IGNORECASE)
RACE = re.compile(r"What is your race[^\r\n]*\?[ \t]*")
SEX = re.compile(r"What is your sex[^\r\n]*\?[ \t]*")
CLASS = re.compile(r"What is your class[^\r\n]*\?[ \t]*")
ALIGNMENT = re.compile(r"Which alignment[^\r\n]*\?[ \t]*")
CUSTOMIZE = re.compile(r"Customize \(Y/N\)\?[ \t]*")
WEAPON = re.compile(r"Your choice\?[ \t]*")
WELCOME = re.compile(r"Welcome back|Welcome to|Reconnecting|You have entered")
BAD_PASSWORD = re.compile(r"Wrong password|That password")

COMMAND_EXPECT = {
    "get": re.compile(r"You get|You do not have|There is no corpse|You can't|You are not carrying", re.IGNORECASE),
    "sacrifice": re.compile(r"Thoth gives|You sacrifice|The corpse|You can't|They aren't here", re.IGNORECASE),
    "hold": re.compile(r"You hold|You light|You do not have|You can't", re.IGNORECASE),
    "wear": re.compile(r"You wear|You do not have|You can't|You are already", re.IGNORECASE),
    "wield": re.compile(r"You wield|You do not have|You can't|It is too heavy", re.IGNORECASE),
    "equipment": re.compile(r"You are using:|Nothing\.", re.IGNORECASE),
    "inventory": re.compile(r"You are carrying:|You are not carrying", re.IGNORECASE),
    "score": re.compile(r"Level\b", re.IGNORECASE),
    "save": re.compile(r"Saving\.", re.IGNORECASE),
    "open": re.compile(r"Ok\.|It's already open|It's locked|You can't|You do not have", re.IGNORECASE),
    "unlock": re.compile(r"\*Click\*|You lack the key|You don't have the key|already locked|It's not closed|You can't", re.IGNORECASE),
    "train": re.compile(r"increases|already at maximum|training sessions|can't do that", re.IGNORECASE),
    "practice": re.compile(r"You practice|now learned|already learned|can't practice|no practice sessions|practice sessions left", re.IGNORECASE),
}

ANSI = re.compile(r"\x1b\[[0-9;?]*[A-Za-z]")

ANSI_BETWEEN = r"(?:\x1b\[[0-9;?]*[A-Za-z])*"

TERMINAL_PATTERNS = [
    re.compile(r"is .*DEAD", re.IGNORECASE),
    re.compile(r"hits the ground .* DEAD", re.IGNORECASE),
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"have" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"been" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"killed", re.IGNORECASE),
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"are" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"DEAD", re.IGNORECASE),
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"flee", re.IGNORECASE),
    re.compile(r"PANIC", re.IGNORECASE),
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"aren't" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"fighting", re.IGNORECASE),
    re.compile(r"They" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"aren't" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"here", re.IGNORECASE),
    re.compile(r"change opponents", re.IGNORECASE),
    re.compile(r"\bflees\b|\bhas fled\b", re.IGNORECASE),
]

FLEE_PATTERNS = [
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"flee", re.IGNORECASE),
    re.compile(r"PANIC", re.IGNORECASE),
    re.compile(r"is .*DEAD", re.IGNORECASE),
    re.compile(r"You" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"aren't" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"fighting", re.IGNORECASE),
    re.compile(r"They" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"aren't" + ANSI_BETWEEN + r"\s+" + ANSI_BETWEEN + r"here", re.IGNORECASE),
]

SCORE_FIELDS = (
    ("level", re.compile(r"Level\s+(\d+)", re.IGNORECASE)),
    ("hit_max", re.compile(r"(\d+)/(\d+) hit", re.IGNORECASE)),
    ("mana_max", re.compile(r"(\d+)/(\d+) mana", re.IGNORECASE)),
    ("move_max", re.compile(r"(\d+)/(\d+) move", re.IGNORECASE)),
    ("practices", re.compile(r"(\d+) practices?", re.IGNORECASE)),
    ("trains", re.compile(r"(\d+) training sessions?", re.IGNORECASE)),
    ("experience", re.compile(r"You have(?: scored)?\s+([0-9,]+)\s+exp", re.IGNORECASE)),
    ("platinum", re.compile(r"(\d+) platinum", re.IGNORECASE)),
    ("gold", re.compile(r"(\d+) gold", re.IGNORECASE)),
    ("silver", re.compile(r"(\d+) silver", re.IGNORECASE)),
    ("carrying", re.compile(r"carrying\s+(\d+)/\d+ items", re.IGNORECASE)),
    ("weight", re.compile(r"weight\s+(\d+)/\d+ pounds", re.IGNORECASE)),
)

STATS = ("strength", "intelligence", "wisdom", "dexterity", "constitution")

ITEM_HEADERS = (
    "You are using:",
    "You are carrying:",
    "You are not wearing anything.",
    "Nothing.",
)


class ScenarioError(Exception):
    """The step file cannot be executed."""


class RunAborted(Exception):
    """The comparison cannot continue."""


class WaitTimeout(Exception):
    """A pattern did not appear before its deadline."""


class TransportClosed(Exception):
    """The peer closed the connection."""


@dataclass
class Capture:
    step: int
    phase: str
    mode: str
    label: str
    system: str
    command: str
    sent: list[str]
    output: str
    prompt: str
    known_reason: str = ""
    notes: list[str] = field(default_factory=list)


@dataclass
class Step:
    index: int
    kind: str
    value: str
    phase: str
    mode: str
    label: str
    system: str
    known_reason: str


class IacFilter:
    """Removes telnet negotiation from a byte stream, holding split sequences."""

    def __init__(self) -> None:
        self.pending = b""

    def feed(self, data: bytes) -> bytes:
        data = self.pending + data
        out = bytearray()
        index = 0

        while index < len(data):
            byte = data[index]

            if byte != 255:
                out.append(byte)
                index += 1
                continue

            if index + 1 >= len(data):
                break

            command = data[index + 1]

            if command in (251, 252, 253, 254):
                if index + 2 >= len(data):
                    break
                index += 3
                continue

            if command == 249:
                index += 2
                continue

            if command == 250:
                end = data.find(b"\xff\xf0", index + 2)
                if end < 0:
                    break
                index = end + 2
                continue

            index += 2

        self.pending = data[index:] if index < len(data) else b""
        return bytes(out)


class Transport:
    def send(self, line: str) -> None:
        raise NotImplementedError

    def read(self, timeout: float) -> bytes:
        raise NotImplementedError

    def close(self) -> None:
        raise NotImplementedError


class TelnetTransport(Transport):
    def __init__(self, host: str, port: int) -> None:
        self.sock = socket.create_connection((host, port), timeout=10)
        self.sock.settimeout(10)
        self.filter = IacFilter()
        self.queue: queue.Queue[bytes | None] = queue.Queue()
        self.closed = False
        self.thread = threading.Thread(target=self._reader, daemon=True)
        self.thread.start()

    def _reader(self) -> None:
        self.sock.settimeout(None)
        while True:
            try:
                data = self.sock.recv(65536)
            except OSError:
                break

            if not data:
                break

            text = self.filter.feed(data)
            if text:
                self.queue.put(text)

        self.closed = True
        self.queue.put(None)

    def send(self, line: str) -> None:
        if self.closed:
            raise TransportClosed("telnet peer is closed")
        self.sock.sendall(line.encode("utf-8") + b"\n")

    def read(self, timeout: float) -> bytes:
        try:
            item = self.queue.get(timeout=timeout)
        except queue.Empty:
            return b""

        if item is None:
            raise TransportClosed("telnet peer closed the connection")

        return item

    def close(self) -> None:
        self.closed = True
        try:
            self.sock.shutdown(socket.SHUT_RDWR)
        except OSError:
            pass
        try:
            self.sock.close()
        except OSError:
            pass


class WebSocketTransport(Transport):
    """A websocat child with binary control frames prefixed by @BIN@."""

    def __init__(self, url: str, client: str, log_path: Path, control_path: Path) -> None:
        self.log_file = log_path.open("a", encoding="utf-8")
        self.control_file = control_path.open("a", encoding="utf-8")
        self.queue: queue.Queue[bytes | None] = queue.Queue()
        self.closed = False
        self.control_buffer = ""
        self.process = subprocess.Popen(
            [client, "-q", "--no-line", "--text", "--binary-prefix=@BIN@", url],
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=self.log_file,
        )
        self.thread = threading.Thread(target=self._reader, daemon=True)
        self.thread.start()
        self.send_control(
            '{"type":"client.hello","protocol":1,"client":"parity"}'
        )

    def _reader(self) -> None:
        assert self.process.stdout is not None
        descriptor = self.process.stdout.fileno()
        while True:
            try:
                data = os.read(descriptor, 4096)
            except OSError:
                break
            if not data:
                break
            self.queue.put(data)

        self.closed = True
        self.queue.put(None)

    def send(self, line: str) -> None:
        # websocat sends one stdin read as one message. An empty line has no bytes, so it
        # needs a newline to become a frame; the server canonicalizes it back to a blank
        # command, which is what the C pager and the MOTD acknowledgement expect.
        self._write(line if line else "\n")

    def send_control(self, payload: str) -> None:
        self._write("@BIN@" + payload)

    def _write(self, line: str) -> None:
        if self.closed or self.process.stdin is None:
            raise TransportClosed("websocket client is closed")
        self.process.stdin.write(line.encode("utf-8"))
        self.process.stdin.flush()

    def read(self, timeout: float) -> bytes:
        try:
            item = self.queue.get(timeout=timeout)
        except queue.Empty:
            return b""

        if item is None:
            raise TransportClosed("websocket client closed the connection")

        return item

    def close(self) -> None:
        self.closed = True
        if self.process.stdin is not None:
            try:
                self.process.stdin.close()
            except OSError:
                pass
        try:
            self.process.wait(timeout=3)
        except subprocess.TimeoutExpired:
            self.process.terminate()
            try:
                self.process.wait(timeout=3)
            except subprocess.TimeoutExpired:
                self.process.kill()
        self.log_file.close()
        self.control_file.close()


def extract_control_frames(text: str, sink: list[str]) -> str:
    """Removes complete @BIN@ JSON frames from a text stream and keeps them."""
    while True:
        start = text.find("@BIN@")
        if start < 0:
            return text

        rest = text[start + 5:]
        if not rest.startswith("{"):
            end = rest.find("\n")
            if end < 0:
                return text
            sink.append(rest[:end])
            text = text[:start] + rest[end + 1:]
            continue

        depth = 0
        in_string = False
        escaped = False
        end = -1

        for index, char in enumerate(rest):
            if in_string:
                if escaped:
                    escaped = False
                elif char == "\\":
                    escaped = True
                elif char == '"':
                    in_string = False
                continue

            if char == '"':
                in_string = True
            elif char == "{":
                depth += 1
            elif char == "}":
                depth -= 1
                if depth == 0:
                    end = index
                    break

        if end < 0:
            return text

        sink.append(rest[:end + 1])
        text = text[:start] + rest[end + 1:]


class Session:
    def __init__(
        self,
        system: str,
        transport: Transport,
        transcript: Path,
        control_log: Path | None = None,
    ) -> None:
        self.system = system
        self.transport = transport
        self.buffer = ""
        self.cursor = 0
        self.transcript = transcript
        self.transcript_file = transcript.open("a", encoding="utf-8")
        self.control_log = control_log
        self.control_file = control_log.open("a", encoding="utf-8") if control_log else None
        self.pending_sent: list[str] = []
        self.notes: list[str] = []
        self.last_output = ""
        self.captures: list[Capture] = []
        self.mask: set[str] = set()
        self.closed = False

    def replace_transport(self, transport: Transport) -> None:
        self.transport.close()
        self.transport = transport
        self.buffer = ""
        self.cursor = 0

    def send(self, line: str, log: bool = True) -> None:
        self.transport.send(line)
        if log:
            self.pending_sent.append(line)
            shown = self._mask(line)
            self.transcript_file.write(f">>> {shown}\n")
            self.transcript_file.flush()

    def _mask(self, text: str) -> str:
        masked = text
        for secret in self.mask:
            if secret:
                masked = masked.replace(secret, "********")
        return masked

    def _pump(self, timeout: float) -> bool:
        try:
            data = self.transport.read(timeout)
        except TransportClosed:
            raise

        if not data:
            return False

        text = data.decode("utf-8", errors="replace")
        if self.control_file is not None:
            frames: list[str] = []
            text = extract_control_frames(text, frames)
            for frame in frames:
                self.control_file.write(frame + "\n")
            self.control_file.flush()

        self.buffer += text
        return True

    def _ensure(self, index: int) -> None:
        if index > 0:
            self.buffer = self.buffer[index:]
            self.cursor -= index

    def _trim(self) -> None:
        if self.cursor > 65536:
            self._ensure(self.cursor - 32768)

    def wait(
        self,
        pattern: re.Pattern[str],
        step: Step,
        timeout: float,
        label: str | None = None,
        command: str | None = None,
    ) -> str:
        deadline = time.monotonic() + timeout

        while True:
            match = pattern.search(self.buffer, self.cursor)
            if match:
                output = self.buffer[self.cursor:match.start()]
                prompt = match.group(0)
                self.cursor = match.end()
                self._record(step, label, command, output, prompt)
                self._trim()
                return prompt

            if time.monotonic() >= deadline:
                tail = self.buffer[max(self.cursor, len(self.buffer) - 500):]
                raise WaitTimeout(
                    f"waited {timeout:.0f}s for {pattern.pattern!r} on {self.system}; "
                    f"tail: {tail!r}"
                )

            self._pump(0.2)

    def wait_any(
        self,
        patterns: Sequence[re.Pattern[str]],
        step: Step,
        timeout: float,
        label: str | None = None,
        command: str | None = None,
    ) -> tuple[int, str]:
        deadline = time.monotonic() + timeout

        while True:
            best: tuple[int, int, re.Match[str]] | None = None

            for index, pattern in enumerate(patterns):
                match = pattern.search(self.buffer, self.cursor)
                if match is None:
                    continue
                if best is None or match.start() < best[1]:
                    best = (index, match.start(), match)

            if best is not None:
                index, start, match = best
                output = self.buffer[self.cursor:start]
                prompt = match.group(0)
                self.cursor = match.end()
                self._record(step, label, command, output, prompt)
                self._trim()
                return index, prompt

            if time.monotonic() >= deadline:
                tail = self.buffer[max(self.cursor, len(self.buffer) - 500):]
                names = ", ".join(pattern.pattern for pattern in patterns)
                raise WaitTimeout(
                    f"waited {timeout:.0f}s for one of [{names}] on {self.system}; "
                    f"tail: {tail!r}"
                )

            self._pump(0.2)

    def capture_until(
        self,
        patterns: Sequence[re.Pattern[str]],
        step: Step,
        timeout: float,
        label: str | None = None,
        command: str | None = None,
        require_prompt: bool = True,
    ) -> tuple[int, str]:
        deadline = time.monotonic() + timeout

        while True:
            best: tuple[int, int, re.Match[str]] | None = None

            for index, pattern in enumerate(patterns):
                match = pattern.search(self.buffer, self.cursor)
                if match is None:
                    continue
                if best is None or match.start() < best[1]:
                    best = (index, match.start(), match)

            if best is not None:
                index, start, match = best

                if require_prompt:
                    prompt_match = PROMPT.search(self.buffer, match.end())
                    if prompt_match is None:
                        if time.monotonic() >= deadline:
                            output = self.buffer[self.cursor:match.end()]
                            self.cursor = match.end()
                            self._record(step, label, command, output, match.group(0))
                            self._trim()
                            return index, match.group(0)
                        self._pump(0.2)
                        continue

                    output = self.buffer[self.cursor:prompt_match.start()]
                    prompt = prompt_match.group(0)
                    self.cursor = prompt_match.end()
                    self._record(step, label, command, output, prompt)
                    self._trim()
                    return index, prompt

                output = self.buffer[self.cursor:match.end()]
                self.cursor = match.end()
                self._record(step, label, command, output, match.group(0))
                self._trim()
                return index, match.group(0)

            if time.monotonic() >= deadline:
                tail = self.buffer[max(self.cursor, len(self.buffer) - 500):]
                names = ", ".join(pattern.pattern for pattern in patterns)
                raise WaitTimeout(
                    f"waited {timeout:.0f}s for one of [{names}] on {self.system}; "
                    f"tail: {tail!r}"
                )

            self._pump(0.2)

    def capture_until_expected(
        self,
        expected: re.Pattern[str],
        step: Step,
        timeout: float,
        label: str,
        command: str,
    ) -> None:
        start = self.cursor
        deadline = time.monotonic() + timeout
        idle_since = time.monotonic()
        blanks = 0

        while time.monotonic() < deadline:
            match = expected.search(self.buffer, self.cursor)
            if match:
                prompt_match = PROMPT.search(self.buffer, match.end())
                if prompt_match is not None:
                    output = self.buffer[start:prompt_match.start()]
                    self.cursor = prompt_match.end()
                    self._record(step, label, command, output, prompt_match.group(0))
                    self._trim()
                    return

            if self._pump(0.25):
                idle_since = time.monotonic()
                continue

            if time.monotonic() - idle_since >= 2.0:
                self.send("", log=False)
                blanks += 1
                idle_since = time.monotonic()
                self.transcript_file.write("<<pager blank>>\n")
                self.transcript_file.flush()

                if blanks >= 40:
                    break

        output = self.buffer[start:self.cursor]
        self._record(step, label, command, output, "")
        raise WaitTimeout(
            f"waited {timeout:.0f}s for {expected.pattern!r} on {self.system}; "
            f"tail: {output[-500:]!r}"
        )

    def capture_pager(self, step: Step, label: str, timeout: float = 120.0) -> None:
        start = self.cursor
        deadline = time.monotonic() + timeout
        blanks = 0
        idle_since = time.monotonic()

        while time.monotonic() < deadline:
            match = PROMPT.search(self.buffer, self.cursor)
            if match:
                output = self.buffer[start:match.start()]
                prompt = match.group(0)
                self.cursor = match.end()
                self._record(step, label, "pager", output, prompt, extra_notes=[f"pager blanks: {blanks}"])
                self._trim()
                return

            if self._pump(0.25):
                idle_since = time.monotonic()
                continue

            if time.monotonic() - idle_since >= 2.0:
                self.send("", log=False)
                blanks += 1
                idle_since = time.monotonic()
                self.transcript_file.write("<<pager blank>>\n")
                self.transcript_file.flush()

                if blanks >= 40:
                    raise WaitTimeout(f"pager on {self.system} did not reach a prompt after 40 blanks")

        raise WaitTimeout(f"pager on {self.system} did not reach a prompt")

    def read_until_close(self, timeout: float) -> str:
        deadline = time.monotonic() + timeout
        output = ""

        while time.monotonic() < deadline:
            try:
                data = self.transport.read(0.25)
            except TransportClosed:
                break

            if data:
                text = data.decode("utf-8", errors="replace")
                if self.control_file is not None:
                    frames: list[str] = []
                    text = extract_control_frames(text, frames)
                    for frame in frames:
                        self.control_file.write(frame + "\n")
                    self.control_file.flush()
                output += text

        return output

    def _record(
        self,
        step: Step,
        label: str | None,
        command: str | None,
        output: str,
        prompt: str,
        extra_notes: Iterable[str] | None = None,
    ) -> None:
        text = normalize_text(output)
        self.last_output = text
        sent = list(self.pending_sent)
        self.pending_sent.clear()

        capture = Capture(
            step=step.index,
            phase=step.phase,
            mode=step.mode,
            label=label or step.label or (sent[-1] if sent else step.value),
            system=self.system,
            command=command or (sent[-1] if sent else step.value),
            sent=sent,
            output=text,
            prompt=prompt,
            known_reason=step.known_reason,
            notes=[*self.notes, *(extra_notes or [])],
        )
        self.notes.clear()
        self.captures.append(capture)

        self.transcript_file.write(
            f"\n===== step {step.index} | {step.phase} | {step.mode} | {capture.label} =====\n"
        )
        for line in sent:
            self.transcript_file.write(f">>> {self._mask(line)}\n")
        self.transcript_file.write(text)
        if prompt:
            self.transcript_file.write(f"<<prompt>> {prompt}\n")
        self.transcript_file.flush()

    def close(self) -> None:
        if self.closed:
            return

        self.closed = True
        try:
            self.transport.close()
        finally:
            self.transcript_file.close()
            if self.control_file is not None:
                self.control_file.close()


def normalize_text(text: str) -> str:
    text = text.replace("\r\n", "\n").replace("\n\r", "\n").replace("\r", "\n")
    text = ANSI.sub("", text)
    text = PROMPT.sub("", text)
    lines = [line.rstrip() for line in text.split("\n")]
    lines = [line for line in lines if line.strip() != "[Hit Return to continue]"]
    while lines and not lines[0]:
        lines.pop(0)
    while lines and not lines[-1]:
        lines.pop()
    return "\n".join(lines)


def parse_scenario(path: Path) -> list[Step]:
    steps: list[Step] = []
    phase = "default"
    mode = "exact"
    known_reason = ""
    label = ""
    system = "both"
    index = 0

    allowed_modes = {"exact", "facts", "items", "known", "ignore"}

    for number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue

        if line.startswith("phase:"):
            payload = line[len("phase:"):].strip().split()
            if not payload:
                raise ScenarioError(f"{path}:{number}: a phase needs a name")
            phase = payload[0]
            mode = payload[1] if len(payload) > 1 else "exact"
            if mode not in allowed_modes:
                raise ScenarioError(f"{path}:{number}: unknown mode {mode!r}")
            known_reason = ""
            continue

        if line.startswith("allow-diff:"):
            known_reason = line[len("allow-diff:"):].strip()
            if not known_reason:
                raise ScenarioError(f"{path}:{number}: allow-diff needs a reason")
            continue

        if line.startswith("capture:"):
            label = line[len("capture:"):].strip()
            if not label:
                raise ScenarioError(f"{path}:{number}: capture needs a label")
            continue

        if line.startswith("system:"):
            system = line[len("system:"):].strip()
            if system not in ("original", "port", "both"):
                raise ScenarioError(f"{path}:{number}: system must be original, port, or both")
            continue

        if line.startswith("wait:"):
            pattern = line[len("wait:"):].strip()
            if not pattern:
                raise ScenarioError(f"{path}:{number}: wait needs a pattern")
            try:
                re.compile(pattern)
            except re.error as error:
                raise ScenarioError(f"{path}:{number}: bad regex {pattern!r}: {error}") from error
            steps.append(Step(index, "wait", pattern, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("command:"):
            command = line[len("command:"):].strip()
            if not command:
                raise ScenarioError(f"{path}:{number}: command needs text")
            steps.append(Step(index, "command", command, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("send:"):
            text = line[len("send:"):].strip()
            steps.append(Step(index, "send", text, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("create:"):
            fields_text = line[len("create:"):].strip()
            fields: dict[str, str] = {}
            for token in shlex.split(fields_text):
                if "=" not in token:
                    raise ScenarioError(f"{path}:{number}: create field {token!r} is not key=value")
                key, value = token.split("=", 1)
                fields[key] = value
            required = {"name", "password", "race", "sex", "class", "alignment", "customize", "weapon"}
            missing = required - fields.keys()
            if missing:
                raise ScenarioError(f"{path}:{number}: create is missing {', '.join(sorted(missing))}")
            steps.append(Step(index, "create", json.dumps(fields, sort_keys=True), phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("sleep:"):
            value = line[len("sleep:"):].strip()
            try:
                float(value)
            except ValueError as error:
                raise ScenarioError(f"{path}:{number}: sleep is not a number") from error
            steps.append(Step(index, "sleep", value, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("combat:"):
            value = line[len("combat:"):].strip()
            parts = value.split()
            if not parts:
                raise ScenarioError(f"{path}:{number}: combat needs a target")
            if len(parts) > 1 and parts[1] not in ("optional", "required"):
                raise ScenarioError(f"{path}:{number}: combat second word must be optional or required")
            steps.append(Step(index, "combat", value, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("cage:"):
            parts = line[len("cage:"):].strip().split()
            if len(parts) != 2:
                raise ScenarioError(f"{path}:{number}: cage needs an enter and a leave direction")
            steps.append(Step(index, "cage", " ".join(parts), phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("expect:"):
            pattern = line[len("expect:"):].strip()
            try:
                re.compile(pattern)
            except re.error as error:
                raise ScenarioError(f"{path}:{number}: bad regex {pattern!r}: {error}") from error
            steps.append(Step(index, "expect", pattern, phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        if line.startswith("note:"):
            steps.append(Step(index, "note", line[len("note:"):].strip(), phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        simple = {
            "pager": "pager",
            "flee": "flee",
            "loot": "loot",
            "quit": "quit",
            "reconnect": "reconnect",
            "wait-file": "wait-file",
            "blob-recover": "blob-recover",
        }
        if line in simple:
            steps.append(Step(index, simple[line], "", phase, mode, label, system, known_reason))
            label = ""
            system = "both"
            index += 1
            continue

        raise ScenarioError(f"{path}:{number}: unknown directive {line!r}")

    if not steps:
        raise ScenarioError(f"{path}: the scenario has no steps")

    return steps


def selected_systems(step: Step) -> list[str]:
    return ["original", "port"] if step.system == "both" else [step.system]


class Executor:
    def __init__(
        self,
        sessions: dict[str, Session],
        steps: list[Step],
        args: argparse.Namespace,
        transport_factory: Callable[[], Transport],
    ) -> None:
        self.sessions = sessions
        self.steps = steps
        self.args = args
        self.transport_factory = transport_factory
        self.notes: list[str] = []
        self.failures: list[str] = []

    def run(self) -> None:
        try:
            for step in self.steps:
                self.execute(step)
        finally:
            for session in self.sessions.values():
                try:
                    session.close()
                except Exception:
                    pass

    def execute(self, step: Step) -> None:
        handler = getattr(self, f"do_{step.kind.replace('-', '_')}", None)
        if handler is None:
            raise RunAborted(f"no handler for {step.kind}")
        handler(step)

    def _session(self, system: str) -> Session:
        return self.sessions[system]

    def transport_factory_for_system(self, system: str) -> Transport:
        time.sleep(1.0)
        return self.transport_factory(system)

    def do_note(self, step: Step) -> None:
        self.notes.append(f"step {step.index}: {step.value}")

    def do_sleep(self, step: Step) -> None:
        time.sleep(float(step.value))

    def do_send(self, step: Step) -> None:
        for system in selected_systems(step):
            self._session(system).send(step.value)

    def do_wait(self, step: Step) -> None:
        pattern = re.compile(step.value)
        for system in selected_systems(step):
            self._session(system).wait(pattern, step, self.args.wait)

    def do_command(self, step: Step) -> None:
        word = step.value.split()[0].lower() if step.value.split() else ""

        for system in selected_systems(step):
            session = self._session(system)
            session.send(step.value)

            expected = COMMAND_EXPECT.get(word)
            if expected is None:
                session.capture_pager(step, step.label or step.value)
            else:
                session.capture_until_expected(
                    expected,
                    step,
                    self.args.wait,
                    step.label or step.value,
                    step.value,
                )

    def do_pager(self, step: Step) -> None:
        for system in selected_systems(step):
            self._session(system).capture_pager(step, step.label or "pager")

    def do_expect(self, step: Step) -> None:
        pattern = re.compile(step.value, re.IGNORECASE)
        for system in selected_systems(step):
            session = self._session(system)
            if not pattern.search(session.last_output):
                self.failures.append(
                    f"step {step.index} on {system}: {step.value!r} not in the last capture"
                )

    def do_create(self, step: Step) -> None:
        fields = json.loads(step.value)
        for system in selected_systems(step):
            session = self._session(system)
            session.mask.add(fields["password"])
            self._create_one(session, fields, step)

    def _create_one(self, session: Session, fields: dict[str, str], step: Step) -> None:
        password = fields["password"]
        session.wait(NAME_PROMPT, step, self.args.wait, label="name prompt", command="name")
        session.send(fields["name"])

        seen_new = False
        for _ in range(8):
            index, prompt = session.wait_any(
                [CONFIRM_NAME, PASSWORD, NEW_PASSWORD, WELCOME, BAD_PASSWORD],
                step,
                self.args.create_wait,
                label="name answer",
                command="name",
            )

            if index == 0:
                session.send("y")
                continue
            if index == 1:
                session.send(password)
                continue
            if index == 2:
                seen_new = True
                break
            if index == 3:
                raise RunAborted(
                    f"the character already exists on {session.system}; start from a clean database"
                )
            if index == 4:
                raise RunAborted(f"the old-password attempt was refused on {session.system}")

        if not seen_new:
            raise RunAborted(f"creation on {session.system} never reached the new-password prompt")

        session.send(password)
        session.wait(RETYPE, step, self.args.create_wait, label="retype password")
        session.send(password)
        session.wait(RACE, step, self.args.create_wait, label="race prompt")
        session.send(fields["race"])
        session.wait(SEX, step, self.args.create_wait, label="sex prompt")
        session.send(fields["sex"])
        session.wait(CLASS, step, self.args.create_wait, label="class prompt")
        session.send(fields["class"])
        session.wait(ALIGNMENT, step, self.args.create_wait, label="alignment prompt")
        session.send(fields["alignment"])
        session.wait(CUSTOMIZE, step, self.args.create_wait, label="customize prompt")
        session.send(fields["customize"])
        session.wait(WEAPON, step, self.args.create_wait, label="weapon prompt")
        session.send(fields["weapon"])

        session.capture_pager(step, "motd")

    def do_combat(self, step: Step) -> None:
        parts = step.value.split()
        target = parts[0]
        optional = len(parts) > 1 and parts[1] == "optional"

        for system in selected_systems(step):
            session = self._session(system)
            time.sleep(0.5)
            session.send(f"kill {target}")

            try:
                index, _ = session.capture_until(
                    TERMINAL_PATTERNS,
                    step,
                    self.args.combat_wait,
                    label=f"kill {target}",
                    command=f"kill {target}",
                )
            except WaitTimeout as error:
                self.failures.append(f"step {step.index} on {system}: {error}")
                if not optional:
                    raise RunAborted(str(error)) from error
                continue

            text = session.last_output
            if re.search(r"You have been killed|You are DEAD", text, re.IGNORECASE):
                raise RunAborted(f"the character died on {system}")

            if index in (6, 7, 8):  # not here, not fighting, change opponents
                if index == 8:
                    # The target changed but the fight continues. Wait for the real ending.
                    session.capture_until(
                        TERMINAL_PATTERNS,
                        step,
                        self.args.combat_wait,
                        label=f"kill {target}",
                        command=f"kill {target}",
                    )
                else:
                    message = f"step {step.index} on {system}: kill {target} did not start a fight"
                    self.failures.append(message)
                    if not optional:
                        raise RunAborted(message)

    def do_flee(self, step: Step) -> None:
        for system in selected_systems(step):
            session = self._session(system)
            for attempt in range(10):
                session.send("flee")
                try:
                    index, _ = session.capture_until(
                        FLEE_PATTERNS,
                        step,
                        self.args.wait,
                        label=f"flee {attempt + 1}",
                        command="flee",
                    )
                except WaitTimeout as error:
                    self.failures.append(f"step {step.index} on {system}: {error}")
                    break

                text = session.last_output
                if re.search(r"You have been killed|You are DEAD", text, re.IGNORECASE):
                    raise RunAborted(f"the character died while fleeing on {system}")
                if index == 1 and "PANIC" in text.upper():
                    time.sleep(3.5)
                    continue
                break

    def do_blob_recover(self, step: Step) -> None:
        for system in selected_systems(step):
            session = self._session(system)
            session.send("look")
            session.wait(PROMPT, step, self.args.wait, label="blob room")
            if "Blob Cage" in session.last_output:
                session.send("up")
                session.wait(PROMPT, step, self.args.wait, label="blob up")
            session.send("west")
            session.wait(PROMPT, step, self.args.wait, label="blob west")

    def do_loot(self, step: Step) -> None:
        time.sleep(3.5)

        for system in selected_systems(step):
            session = self._session(system)
            session.send("get all corpse")
            session.capture_until_expected(
                COMMAND_EXPECT["get"],
                step,
                self.args.wait,
                "loot",
                "get all corpse",
            )
            session.send("sacrifice corpse")
            session.capture_until_expected(
                COMMAND_EXPECT["sacrifice"],
                step,
                self.args.wait,
                "sacrifice",
                "sacrifice corpse",
            )

    def do_cage(self, step: Step) -> None:
        enter, leave = step.value.split()
        for system in selected_systems(step):
            session = self._session(system)
            session.send(enter)
            session.wait(PROMPT, step, self.args.wait, label=f"enter {enter}")

        self.do_combat(Step(step.index, "combat", "monster optional", step.phase, step.mode, "cage kill", step.system, step.known_reason))
        self.do_loot(Step(step.index, "loot", "", step.phase, step.mode, "cage loot", step.system, step.known_reason))

        for system in selected_systems(step):
            session = self._session(system)
            session.send(leave)
            session.wait(PROMPT, step, self.args.wait, label=f"leave {leave}")

    def do_quit(self, step: Step) -> None:
        for system in selected_systems(step):
            session = self._session(system)
            session.send("quit")
            output = session.read_until_close(6)
            session._record(step, "quit", "quit", output, "")  # noqa: SLF001 - the session owns the log
            session.transport.close()

    def do_wait_file(self, step: Step) -> None:
        if not self.args.port_db:
            time.sleep(2)
            return

        path = Path(self.args.port_db)
        deadline = time.monotonic() + 30

        while time.monotonic() < deadline:
            if path.exists():
                try:
                    with sqlite3.connect(path) as connection:
                        row = connection.execute(
                            "SELECT 1 FROM characters WHERE name_normalized = ? LIMIT 1",
                            (self.args.name.lower(),),
                        ).fetchone()
                    if row:
                        return
                except sqlite3.Error:
                    pass
            time.sleep(0.5)

        raise RunAborted("the port database did not gain the character row")

    def do_reconnect(self, step: Step) -> None:
        for system in selected_systems(step):
            session = self._session(system)
            session.replace_transport(self.transport_factory_for_system(system))
            session.wait(NAME_PROMPT, step, self.args.create_wait, label="relogin name")
            session.send(self.args.name)
            session.wait(PASSWORD, step, self.args.create_wait, label="relogin password")
            session.send(self.args.password)
            session.capture_pager(step, "relogin")


def extract_score(text: str) -> dict[str, int]:
    facts: dict[str, int] = {}

    for key, pattern in SCORE_FIELDS:
        match = pattern.search(text)
        if match is None:
            continue
        if key in ("hit_max", "mana_max", "move_max"):
            facts[key] = int(match.group(2))
        else:
            facts[key] = int(match.group(1).replace(",", ""))

    for stat in STATS:
        pattern = re.compile(rf"{stat[:3]}\w*\s*:?\s*(\d+)(?:\((\d+)\))?", re.IGNORECASE)
        match = pattern.search(text)
        if match:
            facts[stat] = int(match.group(2) or match.group(1))

    return facts


def extract_combat(text: str) -> dict[str, object]:
    upper = text.upper()
    return {
        "dead": " IS DEAD" in upper or "HITS THE GROUND" in upper,
        "player_dead": "YOU HAVE BEEN KILLED" in upper or "YOU ARE DEAD" in upper,
        "fled": "YOU FLEE" in upper,
        "panic": "PANIC" in upper,
        "corpse": "CORPSE" in upper,
    }


def parse_get_items(text: str) -> Counter[str]:
    items: Counter[str] = Counter()

    for line in text.splitlines():
        line = line.strip()
        match = re.search(r"You get (.+?) from (.+?)\.", line)
        if match:
            items[match.group(1)] += 1
            continue
        match = re.search(r"You get (.+?)\.", line)
        if match:
            items[match.group(1)] += 1

    return items


def parse_item_list(text: str) -> Counter[str]:
    items: Counter[str] = Counter()

    for line in text.splitlines():
        line = line.strip()
        if not line or line in ITEM_HEADERS or line == "[Hit Return to continue]":
            continue
        if line.startswith(">>>") or line.startswith("<<prompt>>"):
            continue

        match = re.match(r"<[^>]+>\s+(.+)$", line)
        if match:
            items[match.group(1)] += 1
            continue

        match = re.match(r"\(\s*(\d+)\)\s+(.+)$", line)
        if match:
            items[match.group(2)] += int(match.group(1))
            continue

        if re.match(r"^(You |It |That |Nothing\.|\[|\(|--)", line):
            continue

        items[line] += 1

    return items


def death_count(text: str) -> int:
    return len(re.findall(r"is .*DEAD|hits the ground .* DEAD", text, re.IGNORECASE))


def phase_deaths(captures: list[Capture], phase: str, system: str) -> int:
    groups: dict[int, list[Capture]] = {}

    for capture in captures:
        if capture.phase == phase and capture.system == system:
            groups.setdefault(capture.step, []).append(capture)

    return sum(
        1
        for caps in groups.values()
        if extract_combat("\n".join(capture.output for capture in caps))["dead"]
    )


def normalize_prompts(prompts: Sequence[str]) -> list[str]:
    normalized: list[str] = []
    old_password_seen = False

    for prompt in prompts:
        prompt = ANSI.sub("", prompt)

        if "Did I get that right" in prompt:
            continue
        if prompt.strip() == "Password:" and not old_password_seen:
            old_password_seen = True
            continue
        normalized.append(re.sub(r"\s+", " ", prompt).strip())

    return normalized


@dataclass
class Diff:
    step: int
    phase: str
    mode: str
    label: str
    kind: str
    known: bool
    reason: str
    detail: str


class Comparator:
    def __init__(self, steps: list[Step], captures: list[Capture]) -> None:
        self.steps = {step.index: step for step in steps}
        self.by_step: dict[int, dict[str, list[Capture]]] = {}

        for capture in captures:
            self.by_step.setdefault(capture.step, {}).setdefault(capture.system, []).append(capture)

    def compare(self) -> tuple[list[Diff], list[str]]:
        diffs: list[Diff] = []
        notes: list[str] = []

        for index in sorted(self.by_step):
            step = self.steps.get(index)
            if step is None:
                continue

            systems = self.by_step[index]
            if "original" not in systems or "port" not in systems:
                missing = "port" if "original" in systems else "original"
                notes.append(
                    f"step {index} ({step.phase}, {step.kind}) ran only on "
                    f"{'original' if 'original' in systems else 'port'}; {missing} skipped by system override"
                )
                continue

            original = systems["original"]
            port = systems["port"]
            original_text = "\n".join(capture.output for capture in original)
            port_text = "\n".join(capture.output for capture in port)

            if step.mode == "ignore":
                continue

            if step.mode == "items":
                original_items = parse_item_list(original_text) + parse_get_items(original_text)
                port_items = parse_item_list(port_text) + parse_get_items(port_text)
                if original_items != port_items:
                    diffs.append(
                        Diff(
                            step=index,
                            phase=step.phase,
                            mode=step.mode,
                            label=step.label or step.kind,
                            kind="items",
                            known=step.mode == "known" or bool(step.known_reason),
                            reason=step.known_reason or ("the phase is marked known" if step.mode == "known" else ""),
                            detail=item_diff(original_items, port_items),
                        )
                    )
                continue

            if step.mode == "facts":
                original_facts = facts_for(step, original_text, original)
                port_facts = facts_for(step, port_text, port)
                if original_facts != port_facts:
                    diffs.append(
                        Diff(
                            step=index,
                            phase=step.phase,
                            mode=step.mode,
                            label=step.label or step.kind,
                            kind="facts",
                            known=step.mode == "known" or bool(step.known_reason),
                            reason=step.known_reason or ("the phase is marked known" if step.mode == "known" else ""),
                            detail=fact_diff(original_facts, port_facts),
                        )
                    )
                continue

            original_prompts = [capture.prompt for capture in original if capture.prompt]
            port_prompts = [capture.prompt for capture in port if capture.prompt]

            if step.phase == "create":
                normalized_original = normalize_prompts(original_prompts)
                normalized_port = normalize_prompts(port_prompts)
                if normalized_original != normalized_port:
                    diffs.append(
                        Diff(
                            step=index,
                            phase=step.phase,
                            mode=step.mode,
                            label="creation prompts",
                            kind="prompts",
                            known=True,
                            reason="the C engine confirms the name; the port asks for an old password first",
                            detail=prompt_diff(original_prompts, port_prompts),
                        )
                    )

                normalized_original_text = normalize_text(original_text)
                normalized_port_text = normalize_text(port_text)

                if normalized_original_text != normalized_port_text:
                    diffs.append(
                        Diff(
                            step=index,
                            phase=step.phase,
                            mode=step.mode,
                            label="creation text",
                            kind="text",
                            known=True,
                            reason="the port has its own greeting and prompt wording; review the raw logs",
                            detail=clip(text_diff(normalized_original_text, normalized_port_text), 6000),
                        )
                    )
                continue

            normalized_original = normalize_text(original_text)
            normalized_port = normalize_text(port_text)

            if normalized_original != normalized_port:
                word = step.value.split()[0].lower() if step.value.split() else ""

                if word in ("inventory", "equipment"):
                    original_items = parse_item_list(normalized_original)
                    port_items = parse_item_list(normalized_port)

                    if original_items == port_items:
                        diffs.append(
                            Diff(
                                step=index,
                                phase=step.phase,
                                mode=step.mode,
                                label=step.label or step.kind,
                                kind="order",
                                known=True,
                                reason="the same items in a different listing order",
                                detail=text_diff(normalized_original, normalized_port),
                            )
                        )
                        continue

                if word == "score" and extract_score(normalized_original) == extract_score(normalized_port):
                    diffs.append(
                        Diff(
                            step=index,
                            phase=step.phase,
                            mode=step.mode,
                            label=step.label or step.kind,
                            kind="format",
                            known=True,
                            reason="the extracted score values match; the C prints permanent(current) stats and the port prints current only",
                            detail=text_diff(normalized_original, normalized_port),
                        )
                    )
                    continue

                diffs.append(
                    Diff(
                        step=index,
                        phase=step.phase,
                        mode=step.mode,
                        label=step.label or step.kind,
                        kind="text",
                        known=step.mode == "known" or bool(step.known_reason),
                        reason=step.known_reason or ("the phase is marked known" if step.mode == "known" else ""),
                        detail=text_diff(normalized_original, normalized_port),
                    )
                )

        return diffs, notes


def facts_for(step: Step, text: str, captures: Sequence[Capture]) -> dict[str, object]:
    facts: dict[str, object] = {}

    score = extract_score(text)
    if score:
        if step.phase in ("key-score", "persist-score"):
            # Combat and level-up draw different numbers of values in the two engines even
            # with the shared stream, so these rolls are reported in the State table rather
            # than compared as facts.
            for key in ("experience", "hit_max", "mana_max", "move_max"):
                score.pop(key, None)

        facts.update(score)

    if step.phase in ("blob", "cages", "key") or step.kind in ("combat", "flee", "cage"):
        facts.update(extract_combat(text))

    items = parse_get_items(text)
    if items:
        facts["items"] = sorted(items.items())

    if step.kind == "command" and step.value.strip().lower() == "look":
        lines = [line for line in text.splitlines() if line.strip()]
        facts["room"] = lines[0] if lines else ""

    facts["prompt"] = re.sub(r"\d+", "#", ANSI.sub("", captures[-1].prompt)).rstrip() if captures else ""

    return facts


def clip(text: str, limit: int) -> str:
    if len(text) <= limit:
        return text
    return text[:limit] + "\n... truncated; see the raw transcripts ..."


def text_diff(original: str, port: str) -> str:
    return "\n".join(
        difflib.unified_diff(
            original.splitlines(),
            port.splitlines(),
            fromfile="original",
            tofile="port",
            lineterm="",
        )
    )


def prompt_diff(original: Sequence[str], port: Sequence[str]) -> str:
    return "\n".join(
        difflib.unified_diff(
            [normalize_prompts([prompt])[0] if normalize_prompts([prompt]) else prompt for prompt in original],
            [normalize_prompts([prompt])[0] if normalize_prompts([prompt]) else prompt for prompt in port],
            fromfile="original prompts",
            tofile="port prompts",
            lineterm="",
        )
    ) + "\n\nRaw original prompts:\n" + "\n".join(original) + "\n\nRaw port prompts:\n" + "\n".join(port)


def item_diff(original: Counter[str], port: Counter[str]) -> str:
    lines: list[str] = []

    for item in sorted(set(original) | set(port)):
        if original[item] == port[item]:
            continue
        lines.append(f"{item}: original={original[item]} port={port[item]}")

    return "\n".join(lines) if lines else "the multisets differ"


def fact_diff(original: dict[str, object], port: dict[str, object]) -> str:
    lines: list[str] = []

    for key in sorted(set(original) | set(port)):
        if original.get(key) == port.get(key):
            continue
        lines.append(f"{key}: original={original.get(key)!r} port={port.get(key)!r}")

    return "\n".join(lines)


def state_tables(captures: list[Capture]) -> str:
    scores: list[tuple[str, str, dict[str, int]]] = []

    for capture in captures:
        if capture.system not in ("original", "port"):
            continue
        if capture.label not in ("score", "relogin score") and "score" not in capture.command:
            continue
        facts = extract_score(capture.output)
        if facts:
            scores.append((capture.system, capture.phase, facts))

    if not scores:
        return "_No score captures._\n"

    keys = sorted({key for _, _, facts in scores for key in facts})
    lines = ["| Phase | System | " + " | ".join(keys) + " |", "|" + "---|" * (len(keys) + 2)]

    for system, phase, facts in scores:
        values = [str(facts.get(key, "")) for key in keys]
        lines.append(f"| {phase} | {system} | " + " | ".join(values) + " |")

    return "\n".join(lines) + "\n"


def outcome_table(captures: list[Capture]) -> str:
    rows: list[tuple[str, str, str, str]] = []

    def add(name: str, original: str, port: str) -> None:
        status = "match" if original == port else "DIFF"
        rows.append((name, original, port, status))

    for phase in ("create", "baseline", "pack", "equip", "train", "practice-final", "blob", "cages", "key", "persist"):
        original = [capture for capture in captures if capture.phase == phase and capture.system == "original"]
        port = [capture for capture in captures if capture.phase == phase and capture.system == "port"]

        if phase == "create":
            add("created", "yes" if original else "no", "yes" if port else "no")
        elif phase == "pack":
            original_items = Counter()
            port_items = Counter()
            for capture in original:
                original_items += parse_get_items(capture.output)
            for capture in port:
                port_items += parse_get_items(capture.output)
            add("survival pack items", str(sum(original_items.values())), str(sum(port_items.values())))
        elif phase == "equip":
            original_items = Counter()
            port_items = Counter()
            for capture in original:
                if capture.label in ("equipment", "inventory"):
                    original_items += parse_item_list(capture.output)
            for capture in port:
                if capture.label in ("equipment", "inventory"):
                    port_items += parse_item_list(capture.output)
            add("equipment and inventory", str(sum(original_items.values())), str(sum(port_items.values())))
        elif phase == "train":
            original_score = next((extract_score(capture.output) for capture in reversed(original) if "Level" in capture.output), {})
            port_score = next((extract_score(capture.output) for capture in reversed(port) if "Level" in capture.output), {})
            add("training sessions left", str(original_score.get("trains", "?")), str(port_score.get("trains", "?")))
        elif phase == "practice-final":
            original_score = next((extract_score(capture.output) for capture in reversed(original) if "Level" in capture.output), {})
            port_score = next((extract_score(capture.output) for capture in reversed(port) if "Level" in capture.output), {})
            add("practice sessions left", str(original_score.get("practices", "?")), str(port_score.get("practices", "?")))
        elif phase in ("blob", "cages", "key"):
            add(f"{phase} deaths", str(phase_deaths(captures, phase, "original")), str(phase_deaths(captures, phase, "port")))
        elif phase == "persist":
            add("relogin captures", str(len(original)), str(len(port)))

    lines = ["| Check | Original | Port | Result |", "|---|---|---|---|"]
    for name, original, port, status in rows:
        lines.append(f"| {name} | {original} | {port} | {status} |")

    original_text = "\n".join(capture.output for capture in captures if capture.system == "original")
    port_text = "\n".join(capture.output for capture in captures if capture.system == "port")
    lines.append(f"| diploma visible | {'yes' if 'mud school diploma' in original_text else 'no'} | {'yes' if 'mud school diploma' in port_text else 'no'} | {'match' if ('mud school diploma' in original_text) == ('mud school diploma' in port_text) else 'DIFF'} |")

    return "\n".join(lines) + "\n"


def write_report(
    path: Path,
    args: argparse.Namespace,
    steps: list[Step],
    captures: list[Capture],
    diffs: list[Diff],
    notes: list[str],
) -> None:
    unexpected = [diff for diff in diffs if not diff.known]
    known = [diff for diff in diffs if diff.known]

    lines: list[str] = []
    lines.append("# ROT 1.4 and RotMud parity run\n")
    lines.append(f"- Original: telnet {args.original}\n")
    lines.append(f"- Port: {args.port}\n")
    lines.append(f"- Scenario: {args.scenario}\n")
    lines.append(f"- Steps: {len(steps)}\n")
    lines.append(f"- Captures: {len(captures)}\n")
    lines.append(f"- Unexpected differences: {len(unexpected)}\n")
    lines.append(f"- Known presentation differences: {len(known)}\n")
    lines.append("\n## Outcome\n\n")
    lines.append(outcome_table(captures))
    lines.append("\n## State\n\n")
    lines.append(state_tables(captures))

    lines.append("\n## Unexpected differences\n\n")
    if not unexpected:
        lines.append("_None._\n")
    for diff in unexpected:
        lines.append(f"### Step {diff.step}: {diff.label}\n\n")
        lines.append(f"- Phase: {diff.phase}\n- Mode: {diff.mode}\n- Kind: {diff.kind}\n\n")
        lines.append("```diff\n" + diff.detail + "\n```\n\n")

    lines.append("\n## Known presentation differences\n\n")
    if not known:
        lines.append("_None._\n")
    for diff in known:
        lines.append(f"### Step {diff.step}: {diff.label}\n\n")
        lines.append(f"- Phase: {diff.phase}\n- Reason: {diff.reason}\n\n")
        lines.append("```diff\n" + diff.detail + "\n```\n\n")

    lines.append("\n## Notes\n\n")
    if not notes:
        lines.append("_None._\n")
    for note in notes:
        lines.append(f"- {note}\n")

    lines.append("\n## Artifacts\n\n")
    lines.append("- original.log: the original engine transcript\n")
    lines.append("- port.log: the port transcript\n")
    lines.append("- port.control.log: the port control frames\n")
    lines.append("- run.json: every capture and diff\n")

    path.write_text("".join(lines), encoding="utf-8")


def compare_rng_traces(out: Path) -> tuple[str, bool]:
    original = out / "original-log" / "parityrng.log"

    if not original.exists():
        original = out / "original-log" / "log" / "parityrng.log"

    port = out / "logs" / "port-rng.log"

    if not original.exists() or not port.exists():
        return ("rng: trace missing; the parity seed probe did not run", False)

    draws = 0

    with original.open("r", encoding="utf-8", errors="replace") as left, port.open(
        "r", encoding="utf-8", errors="replace"
    ) as right:
        while True:
            a = left.readline()
            b = right.readline()

            if not a and not b:
                return (f"rng: {draws} draws matched", False)

            if not a or not b:
                return (f"rng: {draws} draws matched; one trace ended", False)

            if a.strip() != b.strip():
                return (
                    f"rng: first divergence at draw {draws}: original {a.strip()} port {b.strip()}",
                    True,
                )

            draws += 1


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", nargs="?", choices=("run", "rng"), default="run")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--scenario", type=Path, default=Path("tools/parity/scenario.steps"))
    parser.add_argument("--original", default="127.0.0.1:4001")
    parser.add_argument("--port", default="ws://127.0.0.1:5000/ws")
    parser.add_argument("--out", type=Path, default=Path("artifacts/parity/run"))
    parser.add_argument("--websocat", default="websocat")
    parser.add_argument("--name", default="Paritytest")
    parser.add_argument("--password", default="parity-secret-1")
    parser.add_argument("--port-db", default="")
    parser.add_argument("--wait", type=float, default=20.0)
    parser.add_argument("--combat-wait", type=float, default=180.0)
    parser.add_argument("--create-wait", type=float, default=60.0)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = build_parser().parse_args(argv)

    try:
        steps = parse_scenario(args.scenario)
    except (OSError, ScenarioError) as error:
        print(f"parity: {error}", file=sys.stderr)
        return 3

    if args.check:
        print(f"parity: {args.scenario} parses as {len(steps)} steps")
        print(f"parity: phases {', '.join(sorted({step.phase for step in steps}))}")
        print(f"parity: systems {', '.join(sorted({step.system for step in steps}))}")
        return 0

    if args.mode == "rng":
        note, bad = compare_rng_traces(args.out)
        print(note)

        report = args.out / "report.md"
        if report.exists():
            with report.open("a", encoding="utf-8") as handle:
                handle.write("\n## RNG stream\n\n- " + note + "\n")

        return 1 if bad else 0

    out: Path = args.out
    out.mkdir(parents=True, exist_ok=True)

    original_log = out / "original.log"
    port_log = out / "port.log"
    port_control = out / "port.control.log"

    for path in (original_log, port_log, port_control):
        path.write_text("", encoding="utf-8")

    host, port_text = args.original.rsplit(":", 1)

    def make_transport(system: str) -> Transport:
        if system == "original":
            return TelnetTransport(host, int(port_text))
        return WebSocketTransport(args.port, args.websocat, out / "websocat.log", port_control)

    sessions: dict[str, Session] = {}

    try:
        sessions["original"] = Session(
            "original",
            make_transport("original"),
            original_log,
        )
        sessions["port"] = Session(
            "port",
            make_transport("port"),
            port_log,
            port_control,
        )
    except Exception as error:
        print(f"parity: could not connect: {error}", file=sys.stderr)
        return 2

    executor = Executor(sessions, steps, args, make_transport)

    try:
        executor.run()
    except Exception as error:
        print(f"parity: run aborted: {error}", file=sys.stderr)
        captures = [capture for session in sessions.values() for capture in session.captures]
        comparator = Comparator(steps, captures)
        diffs, notes = comparator.compare()
        notes.extend(executor.failures)
        notes.append(f"run aborted: {error}")
        write_report(out / "report.md", args, steps, captures, diffs, notes)
        (out / "run.json").write_text(
            json.dumps(
                {
                    "captures": [capture.__dict__ for capture in captures],
                    "diffs": [diff.__dict__ for diff in diffs],
                    "notes": notes,
                    "aborted": str(error),
                },
                indent=2,
            ),
            encoding="utf-8",
        )
        return 2

    captures = [capture for session in sessions.values() for capture in session.captures]
    comparator = Comparator(steps, captures)
    diffs, notes = comparator.compare()
    notes.extend(executor.failures)

    write_report(out / "report.md", args, steps, captures, diffs, notes)
    (out / "run.json").write_text(
        json.dumps(
            {
                "captures": [capture.__dict__ for capture in captures],
                "diffs": [diff.__dict__ for diff in diffs],
                "notes": notes,
            },
            indent=2,
        ),
        encoding="utf-8",
    )

    unexpected = [diff for diff in diffs if not diff.known]
    print(f"parity: report {out / 'report.md'}")
    print(f"parity: {len(captures)} captures, {len(diffs)} differences, {len(unexpected)} unexpected")
    for diff in unexpected:
        print(f"parity: step {diff.step} {diff.phase} {diff.label}: {diff.kind} difference", file=sys.stderr)
    for note in notes:
        print(f"parity: note: {note}", file=sys.stderr)

    return 1 if unexpected else 0


if __name__ == "__main__":
    raise SystemExit(main())
