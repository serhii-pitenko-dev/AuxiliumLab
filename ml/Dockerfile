# Built from the repository root (see compose.yaml), because the contract is outside ml/.

# Makes the Python files of the contract. They are not committed.
# The digest is Python 3.13.18. Both stages use the same image.
FROM python:3.13-slim@sha256:8ecf205d1da0963036b80808e1d91b2a92c6eb305ecf9e663b5b4934e33d0f1f AS contract
WORKDIR /contract
COPY ml/requirements-build.txt .
RUN pip install --no-cache-dir --root-user-action=ignore --disable-pip-version-check -r requirements-build.txt
COPY contracts/trainer.proto .
RUN mkdir generated && python -m grpc_tools.protoc -I. --python_out=generated --grpc_python_out=generated trainer.proto

FROM python:3.13-slim@sha256:8ecf205d1da0963036b80808e1d91b2a92c6eb305ecf9e663b5b4934e33d0f1f
WORKDIR /app
ENV PYTHONUNBUFFERED=1 PYTHONPATH=/app
RUN useradd --create-home --uid 1000 trainer
COPY ml/requirements.txt .
RUN pip install --no-cache-dir --root-user-action=ignore --disable-pip-version-check -r requirements.txt
COPY --from=contract /contract/generated ./
COPY ml/trainer ./trainer
COPY ml/tests ./tests
COPY ml/*.py ./
USER trainer
CMD ["python", "-m", "trainer"]
