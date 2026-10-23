"""Report design integrity only; these checks are not product testcase counts."""
import json
from collections import Counter
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]

class ScopeDesignTests(unittest.TestCase):
    def setUp(self):
        self.data=json.loads((Path(__file__).with_name('scope-v2.json')).read_text(encoding='utf-8'))

    def test_inventory_is_unique_and_totals_match_the_feature_matrix(self):
        cases=self.data['cases'];ids=[c['id']for c in cases]
        self.assertEqual(len(ids),len(set(ids)))
        self.assertEqual(len(cases),self.data['total'])
        self.assertEqual(dict(Counter(c['level']for c in cases)),self.data['counts'])
        groups={g['code']:g for g in self.data['groups']}
        self.assertEqual(set(c['area']for c in cases),set(groups))
        for area,g in groups.items():
            actual=Counter(c['level']for c in cases if c['area']==area)
            self.assertEqual([actual['UT'],actual['IT'],actual['ST']],
                [len(g['units']),len(g['integrations']),len(g['systems'])])
        for c in cases:
            self.assertTrue(c['title'].strip())
            self.assertTrue(c['requirement'].strip())
            if c['level']=='UT':self.assertIn(c['kind'],['N','A','B'])

    def test_candidate_paths_are_real_and_design_does_not_claim_execution(self):
        self.assertFalse(self.data['implementationComplete'])
        self.assertFalse(self.data['originalTestSuitesModified'])
        for c in self.data['cases']:
            self.assertEqual(c['designStatus'],'DESIGNED')
            self.assertEqual(c['executionStatus'],'NOT_RUN')
            self.assertIsNone(c['selector'])
            self.assertTrue(c['candidateSourceFiles'])
            for source in c['candidateSourceFiles']:
                path=(ROOT/source).resolve()
                self.assertTrue(path.is_relative_to(ROOT.resolve()))
                self.assertTrue(path.is_file(),source)

    def test_critical_registration_requirements_have_a_system_case(self):
        system_areas={c['area']for c in self.data['cases']if c['level']=='ST'}
        self.assertTrue({'AUTH','TENANT','PAY','EVENT','QR','MATCH','CHAT','RAG','ML','NOTIFY','CACHE','OPS'}<=system_areas)
        self.assertEqual(len({c['title']for c in self.data['cases']}),len(self.data['cases']))

if __name__=='__main__':unittest.main()
