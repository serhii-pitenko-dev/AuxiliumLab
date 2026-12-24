"""The model file that Host plays with."""

import torch
from stable_baselines3.common.policies import ActorCriticPolicy


class ActionLogits(torch.nn.Module):
    """The part of the network that chooses the action, without the one that estimates the reward to come."""

    def __init__(self, policy: ActorCriticPolicy):
        super().__init__()
        self._policy = policy

    def forward(self, inputs: torch.Tensor) -> torch.Tensor:
        policy = self._policy
        features = policy.extract_features(inputs, policy.pi_features_extractor)
        return policy.action_net(policy.mlp_extractor.forward_actor(features))


def to_onnx(policy: ActorCriticPolicy) -> bytes:
    program = torch.onnx.export(
        ActionLogits(policy).eval(),
        # Two rows: with one the exporter could take the size of the batch as fixed.
        (torch.zeros(2, *policy.observation_space.shape),),
        dynamo=True,
        verbose=False,
        input_names=["input"],
        output_names=["logits"],
        dynamic_shapes=({0: "batch"},),
    )
    return program.model_proto.SerializeToString()
