"""L'image Docker et le chart Helm : construits et lancés comme dans Kubernetes."""

import shutil
import subprocess
import time
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import urlopen

import pytest

SERVICE_DIRECTORY = Path(__file__).parents[1]
CHART_DIRECTORY = SERVICE_DIRECTORY.parents[1] / "infra" / "helm" / "charts" / "delivery-service"
IMAGE = "delivery-service:test"
STARTUP_TIMEOUT_SECONDS = 30


def run(*command: str | Path) -> str:
    completed = subprocess.run(command, capture_output=True, text=True, encoding="utf-8")
    assert completed.returncode == 0, completed.stdout + completed.stderr
    return completed.stdout.strip()


def wait_for_status(url: str) -> int:
    deadline = time.monotonic() + STARTUP_TIMEOUT_SECONDS
    while True:
        try:
            with urlopen(url, timeout=5) as response:
                return response.status
        except HTTPError as error:
            return error.code
        except OSError:
            if time.monotonic() > deadline:
                raise
            time.sleep(0.5)


@pytest.fixture
def container():
    """Le service dans son image, sans base ni broker, avec les mêmes restrictions que dans le chart."""
    run("docker", "build", "--tag", IMAGE, SERVICE_DIRECTORY)
    restrictions = ("--read-only", "--tmpfs", "/tmp", "--cap-drop", "ALL")
    ports = ("--publish", "127.0.0.1::8080", "--publish", "127.0.0.1::8081")
    # Obligatoire pour démarrer, mais jamais appelé : les sondes n'ont pas de jeton.
    keycloak = ("--env", "AUTH_AUTHORITY=https://keycloak.test/realms/goodfood")
    container_id = run("docker", "run", "--detach", *restrictions, *ports, *keycloak, IMAGE)
    yield container_id
    run("docker", "rm", "--force", container_id)


@pytest.mark.skipif(shutil.which("docker") is None, reason="Docker absent")
def test_the_image_starts_without_root_nor_writable_disk(container):
    api_address = run("docker", "port", container, "8080/tcp")
    metrics_address = run("docker", "port", container, "8081/tcp")

    statuses = {
        "live": wait_for_status(f"http://{api_address}/health/live"),
        "ready": wait_for_status(f"http://{api_address}/health/ready"),
        "metrics": wait_for_status(f"http://{metrics_address}/metrics"),
    }

    # Sans base, le service est vivant mais pas prêt.
    assert statuses == {"live": 200, "ready": 503, "metrics": 200}
    assert run("docker", "exec", container, "id", "-u") == "10001"


@pytest.mark.skipif(shutil.which("helm") is None, reason="Helm absent")
def test_the_chart_is_valid():
    # Donnée par le chart parent (infra/helm/values.yaml).
    public_url = "global.publicUrl=http://goodfood.test"

    run("helm", "lint", "--strict", CHART_DIRECTORY, "--set", public_url)
    manifests = run("helm", "template", "goodfood", CHART_DIRECTORY, "--set", public_url)

    assert "kind: Deployment" in manifests
    assert "kind: Service" in manifests
    assert "http://goodfood.test/realms/goodfood" in manifests
