import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from fetch_cc0 import credits_markdown  # noqa: E402


def entry(**kw):
    base = {"name": "boulder_01", "source": "Poly Haven",
            "url": "https://polyhaven.com/a/boulder_01", "license": "CC0"}
    base.update(kw)
    return base


def test_one_row_per_entry():
    md = credits_markdown([entry(), entry(name="Rock030", source="ambientCG",
                                          url="https://ambientcg.com/a/Rock030")])
    assert "| boulder_01 | Poly Haven | https://polyhaven.com/a/boulder_01 | CC0 |" in md
    assert "| Rock030 | ambientCG | https://ambientcg.com/a/Rock030 | CC0 |" in md


def test_non_cc0_rejected():
    with pytest.raises(ValueError):
        credits_markdown([entry(license="CC-BY 4.0")])


def test_tools_listed_outside_cc0_table():
    from fetch_cc0 import tools_markdown
    md = tools_markdown([entry(name="MPFB add-on", license="GPL-3.0-or-later")])
    assert "GPL-3.0-or-later, tool only, not redistributed" in md
    assert "| CC0 |" not in md
