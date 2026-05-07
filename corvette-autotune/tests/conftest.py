import pytest
from ._synthetic import make_synthetic_log


@pytest.fixture
def synthetic_log():
    return make_synthetic_log()
