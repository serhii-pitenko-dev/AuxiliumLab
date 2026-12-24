"""The health check of the container: python -m trainer.healthcheck. Fails with an exception."""

import grpc

import trainer_pb2 as pb
import trainer_pb2_grpc

if __name__ == "__main__":
    with grpc.insecure_channel("127.0.0.1:50051") as channel:
        trainer_pb2_grpc.TrainerStub(channel).GetStatus(pb.StatusRequest(), timeout=5)
