"""Starts the trainer: python -m trainer"""

import logging
import os
import signal
import sys

from trainer.known_warnings import hide_known_warnings
from trainer.service import serve

ADDRESS = "0.0.0.0:50051"  # inside the container; compose.yaml opens it only for this computer

log = logging.getLogger("trainer")


def main() -> None:
    logging.basicConfig(stream=sys.stdout, level=logging.WARNING, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    log.setLevel(logging.INFO)
    logging.captureWarnings(True)
    hide_known_warnings()

    # Blocked before any other thread exists, so that only sigwait gets them.
    stop_signals = {signal.SIGTERM, signal.SIGINT}
    signal.pthread_sigmask(signal.SIG_BLOCK, stop_signals)

    server, _ = serve(ADDRESS)
    log.info("Ready on %s", ADDRESS)
    stop_signal = signal.sigwait(stop_signals)
    log.info("%s received, the trainer stops", signal.Signals(stop_signal).name)
    server.stop(grace=None).wait()
    logging.shutdown()
    # Without waiting for a learning that still runs: there is nothing to save.
    os._exit(0)


if __name__ == "__main__":
    main()
