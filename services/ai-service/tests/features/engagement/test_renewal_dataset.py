"""Observed outcomes CSV: rows exported before association comparison and rows carrying their association's average."""
import pytest

from app.features.engagement.renewal_dataset import read_csv_text

BASE = ("company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,"
        "days_to_term_end,non_renewal,observed_on,outcome_source")
EXTRA = (",events_offered,community_offered,association_members,association_events_attended,association_events_offered,"
         "association_community_participations,association_community_offered,association_b2b_activity,association_total_activity")
ROW = "k1,1,0,,0,3,30,1,2026-10-01,PAID_MEMBERSHIP_TERMS_V1"


def test_rows_without_the_new_columns_are_still_read():
    row = read_csv_text(f"{BASE}\n{ROW}\n")[0]

    assert (row.observation.events_offered, row.association) == (None, None)


def test_offers_and_association_average_are_read():
    row = read_csv_text(f"{BASE}{EXTRA}\n{ROW},2,3,12,0.5,2,1.25,3,0.4,2.1\n")[0]

    assert (row.observation.events_offered, row.observation.community_offered) == (2, 3)
    assert (row.association.members, row.association.community_participations, row.association.total_activity) == (12, 1.25, 2.1)


def test_row_exported_before_comparison_has_empty_association():
    row = read_csv_text(f"{BASE}{EXTRA}\n{ROW},,,,,,,,,\n")[0]

    assert (row.observation.events_offered, row.association) == (None, None)


@pytest.mark.parametrize("values", ["2,3,12,0.5,,1.25,3,0.4,2.1", "2,3,12,0.5,2,1.25,3,0.4,nan", "2,3,0,0.5,2,1.25,3,0.4,2.1"])
def test_malformed_association_average_is_rejected_as_bad_data(values):
    with pytest.raises(ValueError):
        read_csv_text(f"{BASE}{EXTRA}\n{ROW},{values}\n")
