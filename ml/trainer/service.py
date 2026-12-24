"""The gRPC service: one training at a time."""

import gc
import logging
import queue
import threading
import traceback
from collections.abc import Iterator
from concurrent import futures

import grpc

import trainer_pb2 as pb
import trainer_pb2_grpc
from trainer.link import HostGone, HostLink, MessageError
from trainer.training import run_training

log = logging.getLogger(__name__)

ALIVE_SECONDS = 10.0
MAX_FAILURE_LENGTH = 4000


class TrainerService(trainer_pb2_grpc.TrainerServicer):
    """The training works on its own thread. The thread of the call only sends, so a sign of life also goes out while
    the trainer learns. The trainer is busy as long as the thread of the training lives, not as long as the call.
    """

    def __init__(self, alive_seconds: float = ALIVE_SECONDS):
        self._alive_seconds = alive_seconds
        self._busy = threading.Lock()

    def GetStatus(self, request: pb.StatusRequest, context: grpc.ServicerContext) -> pb.StatusReply:
        return pb.StatusReply(busy=self._busy.locked())

    def Train(
        self, request_iterator: Iterator[pb.HostMessage], context: grpc.ServicerContext
    ) -> Iterator[pb.TrainerMessage]:
        if not self._busy.acquire(blocking=False):
            log.info("A second training was refused")
            context.abort(grpc.StatusCode.RESOURCE_EXHAUSTED, "The trainer is busy with another training.")
        link = HostLink(request_iterator)
        if not context.add_callback(link.host_is_gone):
            link.host_is_gone()
        threading.Thread(target=self._work, args=(link,), name="training", daemon=True).start()

        while True:
            try:
                message = link.next_outgoing(self._alive_seconds)
            except queue.Empty:
                message = pb.TrainerMessage(alive=pb.Alive())
            if message is None:
                return
            yield message

    def _work(self, link: HostLink) -> None:
        try:
            failure = self._run(link)
            # The memory of the last rollout; the objects of the library refer to each other.
            gc.collect()
            # First free, then the last message: who sees the end of the call can start the next training at once.
            self._busy.release()
            if failure is not None:
                link.send(pb.TrainerMessage(failure=pb.Failure(text=failure[-MAX_FAILURE_LENGTH:])))
        except HostGone:
            pass  # nobody waits for the failure
        finally:
            # Whatever happens: without it the call would send signs of life for ever.
            link.finish()

    @staticmethod
    def _run(link: HostLink) -> str | None:
        """Returns the text of the failure, None when the training is over without one."""
        try:
            run_training(link)
        except HostGone:
            log.info("The call is over, the training ends")
        except MessageError as error:
            log.error("Training failed: %s", error)
            return str(error)
        except Exception:
            log.exception("Training failed")
            return traceback.format_exc()
        return None


def serve(address: str, alive_seconds: float = ALIVE_SECONDS) -> tuple[grpc.Server, int]:
    """Starts the server and returns it with its port. Keep the server: without a reference Python deletes it, and the
    port closes."""
    server = grpc.server(futures.ThreadPoolExecutor(max_workers=8, thread_name_prefix="call"))
    trainer_pb2_grpc.add_TrainerServicer_to_server(TrainerService(alive_seconds), server)
    port = server.add_insecure_port(address)
    server.start()
    return server, port
