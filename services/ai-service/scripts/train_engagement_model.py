"""Train/compare Logistic Regression and Random Forest with company-disjoint holdouts.

Input is count history CSV, not private text. Label = no meaningful activity in
the FOLLOWING thirty days when opportunities existed. Never label from rule score.
Exports bounded JSON inference, not pickle/joblib executable objects.
"""
from __future__ import annotations
import argparse
import csv
from datetime import datetime,timedelta,timezone
import json
from pathlib import Path
import sys
from types import SimpleNamespace
import uuid

sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from app.services.engagement_features import SIGNALS,FEATURE_NAMES,FEATURE_VERSION,features
from app.services.engagement_ml import probability,validate_artifact,predict
from app.services.engagement_renewal_labels import RENEWAL_TARGET, load_renewal_rows


def load_rows(path):
    vectors=[];labels=[];groups=[];synthetic=[];seen=set()
    with Path(path).open(encoding='utf-8-sig',newline='') as source:
        for row in csv.DictReader(source):
            end=datetime.fromisoformat(row['window_end'])
            observed=datetime.fromisoformat(row['label_observed_at'])
            if end.utcoffset()!=timedelta(0) or observed.utcoffset()!=timedelta(0) or observed<end+timedelta(days=30) or observed>datetime.now(timezone.utc):
                raise ValueError('Future thirty-day label window is not fully observed.')
            future=int(row['future_meaningful_count']);opportunities=int(row['future_opportunities'])
            if future<0 or opportunities<0:raise ValueError('Negative future count.')
            if opportunities==0:continue
            if any(row[code+'_available'] not in {'true','false'} for code in SIGNALS):raise ValueError('Invalid availability flag.')
            signals=[SimpleNamespace(code=code,value=int(row[code]),available=row[code+'_available']=='true') for code in SIGNALS]
            vector=features(signals)
            if vector is None:continue
            if not row['company_key'] or row['synthetic'] not in {'true','false'}:raise ValueError('Missing cohort metadata.')
            identity=(row['company_key'],end)
            if identity in seen:raise ValueError('Duplicate company window.')
            seen.add(identity)
            vectors.append(vector);labels.append(int(future==0));groups.append(row['company_key'])
            synthetic.append(row['synthetic']=='true')
    if len(vectors)<100 or len(set(groups))<30 or min(labels.count(0),labels.count(1))<10:
        raise ValueError('Insufficient labeled examples/groups for three-way evaluation.')
    if any(synthetic) and not all(synthetic):raise ValueError('Do not mix synthetic and observed cohorts in one score report.')
    return vectors,labels,groups,all(synthetic)


def split_groups(groups,seed):
    import numpy as np
    unique=np.array(sorted(set(groups)));np.random.default_rng(seed).shuffle(unique)
    a=int(len(unique)*.7);b=int(len(unique)*.85)
    sets=[set(unique[:a]),set(unique[a:b]),set(unique[b:])]
    assert not any(sets[i]&sets[j] for i in range(3) for j in range(i+1,3))
    return [[i for i,key in enumerate(groups) if key in group] for group in sets]


def export_model(model):
    if hasattr(model,'named_steps'):
        scaler=model.named_steps['scale'];estimator=model.named_steps['model']
        return dict(kind='logistic_regression',coefficients=estimator.coef_[0].tolist(),
            intercept=float(estimator.intercept_[0]),mean=scaler.mean_.tolist(),scale=scaler.scale_.tolist())
    trees=[];positive=list(model.classes_).index(1)
    for estimator in model.estimators_:
        tree=estimator.tree_;values=tree.value[:,0,:]
        trees.append(dict(left=tree.children_left.tolist(),right=tree.children_right.tolist(),
            feature=tree.feature.tolist(),threshold=tree.threshold.tolist(),
            probability=(values[:,positive]/values.sum(axis=1)).tolist()))
    return dict(kind='random_forest',trees=trees)


def metrics(y,p):
    import numpy as np
    from sklearn.metrics import roc_auc_score,f1_score,brier_score_loss,precision_score,recall_score
    labels=np.asarray(p)>=.5
    return dict(auc=float(roc_auc_score(y,p)),f1=float(f1_score(y,labels,zero_division=0)),
        precision=float(precision_score(y,labels,zero_division=0)),recall=float(recall_score(y,labels,zero_division=0)),
        brier=float(brier_score_loss(y,p)))


def train(input_file,output_dir,seed=20261021,*,target='activity',baseline_file=None):
    import numpy as np
    import sklearn
    from sklearn.pipeline import Pipeline
    from sklearn.preprocessing import StandardScaler
    from sklearn.linear_model import LogisticRegression
    from sklearn.ensemble import RandomForestClassifier
    if target not in {'activity','nonrenewal'}:raise ValueError('Unsupported target.')
    vectors,labels,groups,synthetic=(load_renewal_rows if target=='nonrenewal' else load_rows)(input_file)
    X=np.asarray(vectors,dtype=float);y=np.asarray(labels,dtype=int)
    train_i,validation_i,test_i=split_groups(groups,seed)
    for indices in (train_i,validation_i,test_i):
        if set(y[indices])!={0,1}:raise ValueError('Each held-out cohort needs both labels.')
    candidates={
        'logistic_regression':Pipeline([('scale',StandardScaler()),('model',LogisticRegression(max_iter=2000,random_state=seed))]),
        'random_forest':RandomForestClassifier(n_estimators=120,max_depth=6,min_samples_leaf=8,n_jobs=1,random_state=seed),
    }
    validation={}
    for name,model in candidates.items():
        model.fit(X[train_i],y[train_i])
        validation[name]=metrics(y[validation_i],model.predict_proba(X[validation_i])[:,list(model.classes_).index(1)])
    selected=max(candidates,key=lambda name:(validation[name]['auc'],validation[name]['f1'],-validation[name]['brier']))
    # Selection uses validation only. The test cohort is evaluated exactly after selection.
    version=('engagement-ml-renewal-' if target=='nonrenewal' else 'engagement-ml-')+datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ')+'-'+uuid.uuid4().hex[:8]
    exports={};tests={};parity={}
    for name,model in candidates.items():
        artifact=dict(format='bizconnect-engagement-json-v1',feature_version=FEATURE_VERSION,feature_names=list(FEATURE_NAMES),
            model_version=version+'-'+('lr' if name=='logistic_regression' else 'rf'),label_horizon_days=30,
            synthetic_only=synthetic,sklearn_version=sklearn.__version__,model=export_model(model))
        if target=='nonrenewal':artifact['prediction_target']=RENEWAL_TARGET
        validate_artifact(artifact)
        expected=model.predict_proba(X[test_i])[:,list(model.classes_).index(1)]
        actual=np.asarray([probability(artifact,row) for row in X[test_i]])
        deviation=float(np.max(np.abs(expected-actual)))
        if deviation>1e-10:raise ValueError('JSON inference differs from fitted sklearn model.')
        parity[name]=deviation;exports[name]=artifact;tests[name]=metrics(y[test_i],expected)
    output=Path(output_dir);output.mkdir(parents=True,exist_ok=True)
    for name,artifact in exports.items():
        with (output/(artifact['model_version']+'.model.json')).open('x',encoding='utf8') as file:
            json.dump(artifact,file,allow_nan=False,separators=(',',':'))
    report=dict(version=version,selected=selected,selection='validation AUC, then F1, then Brier; test not used for selection',
        data_origin='SYNTHETIC_DEMO_ONLY' if synthetic else 'OBSERVED_RENEWALS' if target=='nonrenewal' else 'OBSERVED_FUTURE_ACTIVITY',
        prediction_target=RENEWAL_TARGET if target=='nonrenewal' else 'ACTIVITY_DROPOFF_NEXT_30_DAYS',
        label='No fully paid contiguous next term by the current term end; only unpaid renewals due within 30 days' if target=='nonrenewal' else 'No meaningful event/community/B2B participation in following 30 days, with opportunities available',
        limitations=['No claim of real-world accuracy from synthetic examples','Probabilities are estimates, not calibrated guarantees',
            'Company-disjoint holdout tests new companies; temporal drift and new-tenant generalization require independent evaluation'],
        rows=len(labels),companies=len(set(groups)),positive_rate=float(y.mean()),
        split_rows=dict(train=len(train_i),validation=len(validation_i),test=len(test_i)),
        group_overlap=False,seed=seed,sklearn_version=sklearn.__version__,feature_names=list(FEATURE_NAMES),
        validation=validation,test=tests,json_inference_max_error=parity,
        training_prior_baseline=metrics(y[test_i],np.full(len(test_i),float(y[train_i].mean()))),
        selected_model_file=exports[selected]['model_version']+'.model.json')
    if baseline_file:
        baseline=validate_artifact(json.loads(Path(baseline_file).read_text(encoding='utf8')))
        if baseline['synthetic_only']!=synthetic:raise ValueError('Baseline and evaluation provenance differ.')
        report['previous_model_comparison']=dict(model_version=baseline['model_version'],
            trained_target=baseline.get('prediction_target','ACTIVITY_DROPOFF_NEXT_30_DAYS'),
            evaluation_target=report['prediction_target'],same_heldout_rows=True,used_for_selection=False,
            metrics=metrics(y[test_i],np.asarray([probability(baseline,row) for row in X[test_i]])))
    report_file=output/(version+'.metrics.json')
    with report_file.open('x',encoding='utf8') as file:json.dump(report,file,ensure_ascii=False,indent=2,allow_nan=False)
    print(json.dumps({k:report[k] for k in ('data_origin','selected','rows','companies','split_rows','validation','test','training_prior_baseline','group_overlap')},ensure_ascii=False))
    return report


def self_test():
    import tempfile
    import unittest
    class Tests(unittest.TestCase):
        def test_availability_and_login_only(self):
            self.assertIsNone(features([SimpleNamespace(code=SIGNALS[0],value=99,available=True)]))
            row=[SimpleNamespace(code=SIGNALS[1],value=999,available=False)]
            self.assertIsNone(features(row))
        def test_invalid_counts(self):
            for value in (-1,float('nan'),1_000_001):
                with self.assertRaises(ValueError):features([SimpleNamespace(code=SIGNALS[1],value=value,available=True)])
        def test_no_identifiers_enter_features(self):
            self.assertEqual(len(FEATURE_NAMES),10)
            self.assertFalse(any('tenant' in x.lower() or 'company' in x.lower() or 'future' in x.lower() for x in FEATURE_NAMES))
        def test_group_split_has_no_overlap(self):
            groups=[str(i//4) for i in range(200)];parts=split_groups(groups,7)
            cohorts=[{groups[i] for i in part} for part in parts]
            self.assertFalse(cohorts[0]&cohorts[1] or cohorts[0]&cohorts[2] or cohorts[1]&cohorts[2])
        def test_missing_artifact_falls_back(self):
            result=predict([SimpleNamespace(code=SIGNALS[1],value=2,available=True)],path='missing-model.json')
            self.assertEqual((result.probability,result.status),(None,'MODEL_UNAVAILABLE'))
        def test_synthetic_model_is_opt_in_and_corruption_is_safe(self):
            artifact=dict(format='bizconnect-engagement-json-v1',feature_version=FEATURE_VERSION,feature_names=list(FEATURE_NAMES),
                model_version='engagement-ml-test',label_horizon_days=30,synthetic_only=True,
                model=dict(kind='logistic_regression',coefficients=[0.]*10,intercept=0.,mean=[0.]*10,scale=[1.]*10))
            with tempfile.TemporaryDirectory() as d:
                path=Path(d)/'model.json';path.write_text(json.dumps(artifact))
                signals=[SimpleNamespace(code=SIGNALS[1],value=2,available=True)]
                self.assertIsNone(predict(signals,path=path,allow_synthetic=False).probability)
                self.assertEqual(predict(signals,path=path,allow_synthetic=True).probability,.5)
                path.write_text('{"format":"invalid"}')
                self.assertEqual(predict(signals,path=path,allow_synthetic=True).status,'MODEL_UNAVAILABLE')
        def test_no_unbounded_tree_cycle(self):
            artifact=dict(model=dict(kind='random_forest',trees=[dict(left=[0],right=[0],feature=[0],threshold=[0.],probability=[.5])]))
            with self.assertRaises(ValueError):probability(artifact,[0.]*10)
        def test_legacy_schema_window_cannot_invoke_ml(self):
            from datetime import timedelta
            from unittest.mock import patch
            from app.services.engagement_risk import calculate_probability
            end=datetime.now(timezone.utc)
            with patch('app.services.engagement_ml.predict',side_effect=AssertionError('Must not invoke model')):
                result=calculate_probability(SimpleNamespace(window_start=end-timedelta(days=7),window_end=end,signals=[]))
            self.assertEqual(result.status,'RULES_ONLY')
        def test_malformed_model_object_falls_back_without_breaking_analysis(self):
            artifact=dict(format='bizconnect-engagement-json-v1',feature_version=FEATURE_VERSION,feature_names=list(FEATURE_NAMES),
                model_version='engagement-ml-test',label_horizon_days=30,synthetic_only=False,model=[])
            with tempfile.TemporaryDirectory() as d:
                path=Path(d)/'invalid.json';path.write_text(json.dumps(artifact))
                result=predict([SimpleNamespace(code=SIGNALS[1],value=1,available=True)],path=path)
                self.assertEqual(result.status,'MODEL_UNAVAILABLE')
        def test_future_labels_cannot_be_used_before_their_window_is_observed(self):
            with tempfile.TemporaryDirectory() as d:
                path=Path(d)/'history.csv'
                with path.open('w',newline='') as output:
                    writer=csv.DictWriter(output,fieldnames=['window_end','label_observed_at'])
                    writer.writeheader();now=datetime.now(timezone.utc)
                    writer.writerow(dict(window_end=now.isoformat(),label_observed_at=(now+timedelta(days=30)).isoformat()))
                with self.assertRaises(ValueError):load_rows(path)
        def test_deeply_nested_corrupt_artifact_uses_rules_fallback(self):
            with tempfile.TemporaryDirectory() as d:
                path=Path(d)/'invalid.json';path.write_text('['*2000+'0'+']'*2000)
                result=predict([SimpleNamespace(code=SIGNALS[1],value=1,available=True)],path=path)
                self.assertEqual(result.status,'MODEL_UNAVAILABLE')
    result=unittest.TextTestRunner(verbosity=2).run(unittest.defaultTestLoader.loadTestsFromTestCase(Tests))
    return 0 if result.wasSuccessful() else 1


def main():
    parser=argparse.ArgumentParser(description='Huấn luyện engagement ML; không gọi DB/provider.')
    parser.add_argument('--input');parser.add_argument('--output-dir');parser.add_argument('--self-test',action='store_true')
    parser.add_argument('--target',choices=['activity','nonrenewal'],default='activity')
    parser.add_argument('--baseline-model')
    args=parser.parse_args()
    if args.self_test:raise SystemExit(self_test())
    if not args.input or not args.output_dir:parser.error('--input and --output-dir are required')
    try:train(args.input,args.output_dir,target=args.target,baseline_file=args.baseline_model)
    except (OSError,ValueError,KeyError,ImportError):parser.exit(1,'Không huấn luyện được; kiểm tra dữ liệu/ML dependency. Không in dữ liệu riêng.\n')


if __name__=='__main__':main()
