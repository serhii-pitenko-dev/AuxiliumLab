"""The exchange of messages with Host during one call of Train."""

import queue
import threading
from collections.abc import Iterator

import grpc

import trainer_pb2 as pb


class HostGone(Exception):
    """The call is over: Host cancelled it, was closed, or the trainer is being stopped."""


class MessageError(Exception):
    """A message of Host that does not fit the contract. The text says what is wrong."""


class HostLink:
    """Used by two threads: the one of the training reads and sends, the one of the call takes what is sent.

    When the call is over, every read and every send of the training raises HostGone. This is how a training ends early.
    """

    def __init__(self, requests: Iterator[pb.HostMessage]):
        self._requests = requests
        self._outgoing: queue.Queue[pb.TrainerMessage | None] = queue.Queue()
        self._gone = threading.Event()

    # Used by the training

    def read(self, expected: str) -> object:
        """Waits for the next message, which has to be of the expected kind, and returns its content."""
        message = self.read_or_end(expected)
        if message is None:
            raise MessageError(f"Host closed its side of the stream, expected was {expected}.")
        return message

    def read_or_end(self, expected: str) -> object | None:
        """As read, but None when Host has closed its side of the stream."""
        if self._gone.is_set():
            raise HostGone
        try:
            message = next(self._requests)
        except StopIteration:
            if self._gone.is_set():
                raise HostGone from None
            return None
        except grpc.RpcError as error:
            raise HostGone from error
        kind = message.WhichOneof("message")
        if kind != expected:
            raise MessageError(f"Host sent {kind or 'an empty message'}, expected was {expected}.")
        return getattr(message, kind)

    def send(self, message: pb.TrainerMessage) -> None:
        if self._gone.is_set():
            raise HostGone
        self._outgoing.put(message)

    # Used by the call

    def next_outgoing(self, timeout: float) -> pb.TrainerMessage | None:
        """The next message for Host, None after the last one. Raises queue.Empty when there is none in time."""
        return self._outgoing.get(timeout=timeout)

    def finish(self) -> None:
        """Nothing is sent any more."""
        self._outgoing.put(None)

    def host_is_gone(self) -> None:
        self._gone.set()
        self.finish()
