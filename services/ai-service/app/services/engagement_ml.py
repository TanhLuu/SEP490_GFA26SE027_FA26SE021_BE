"""Versioned JSON inference for sklearn-trained models; never unpickle an artifact."""
from dataclasses import dataclass
from functools import lru_cache
import json
import math
import os
from pathlib import Path
import re

from app.services.engagement_features import FEATURE_NAMES,FEATURE_VERSION,features
from app.services.engagement_renewal_labels import RENEWAL_MODEL_PREFIX, RENEWAL_TARGET, eligible_for_renewal_prediction


@dataclass(frozen=True)
class RiskPrediction:
    probability:float|None
    model_version:str|None
    status:str


def finite(values):return all(isinstance(x,(int,float)) and not isinstance(x,bool) and math.isfinite(x) for x in values)


def validate_artifact(value):
    if (not isinstance(value,dict) or value.get('format')!='bizconnect-engagement-json-v1'
            or value.get('feature_version')!=FEATURE_VERSION or value.get('feature_names')!=list(FEATURE_NAMES)
            or not re.fullmatch(r'engagement-ml-[A-Za-z0-9_-]{1,90}',value.get('model_version',''))
            or value.get('label_horizon_days')!=30 or not isinstance(value.get('synthetic_only'),bool)):
        raise ValueError('Unsupported engagement artifact metadata.')
    model=value['model'];size=len(FEATURE_NAMES)
    renewal=value['model_version'].startswith(RENEWAL_MODEL_PREFIX)
    if renewal != (value.get('prediction_target')==RENEWAL_TARGET):raise ValueError('Model version/target mismatch.')
    if value.get('prediction_target') not in (None,RENEWAL_TARGET,'ACTIVITY_DROPOFF_NEXT_30_DAYS'):raise ValueError('Unknown prediction target.')
    if not isinstance(model,dict):raise ValueError('Invalid model object.')
    if model.get('kind')=='logistic_regression':
        for field in ('coefficients','mean','scale'):
            if len(model.get(field,[]))!=size or not finite(model[field]):raise ValueError('Invalid regression array.')
        if not finite([model.get('intercept')]) or any(x<=0 for x in model['scale']):raise ValueError('Invalid regression scale.')
    elif model.get('kind')=='random_forest':
        trees=model.get('trees')
        if not isinstance(trees,list) or not 1<=len(trees)<=512:raise ValueError('Invalid forest.')
        for tree in trees:
            if not isinstance(tree,dict):raise ValueError('Invalid tree object.')
            n=len(tree.get('left',[]))
            if not 1<=n<=8192 or any(len(tree.get(f,[]))!=n for f in ('right','feature','threshold','probability')):
                raise ValueError('Invalid tree dimensions.')
            if not finite(tree['threshold']) or not finite(tree['probability']) or any(not 0<=p<=1 for p in tree['probability']):
                raise ValueError('Invalid tree values.')
            for left,right,feature in zip(tree['left'],tree['right'],tree['feature']):
                if not all(isinstance(x,int) and not isinstance(x,bool) for x in (left,right,feature)):
                    raise ValueError('Invalid tree index type.')
                if left==-1 and right==-1:continue
                if not (0<=left<n and 0<=right<n and 0<=feature<size):raise ValueError('Invalid tree index.')
    else:raise ValueError('Unknown model type.')
    return value


def probability(artifact,vector):
    if len(vector)!=len(FEATURE_NAMES) or not finite(vector):raise ValueError('Invalid feature vector.')
    model=artifact['model']
    if model['kind']=='logistic_regression':
        score=model['intercept']+sum(c*(x-m)/s for c,x,m,s in zip(model['coefficients'],vector,model['mean'],model['scale']))
        if not math.isfinite(score):raise ValueError('Non-finite regression score.')
        result=1/(1+math.exp(-score)) if score>=0 else math.exp(score)/(1+math.exp(score))
    else:
        estimates=[]
        for tree in model['trees']:
            node=0
            for _ in range(128):
                if tree['left'][node]==-1:
                    estimates.append(tree['probability'][node]);break
                node=tree['left'][node] if vector[tree['feature'][node]]<=tree['threshold'][node] else tree['right'][node]
            else:raise ValueError('Cyclic or excessively deep tree.')
        result=sum(estimates)/len(estimates)
    if not math.isfinite(result) or not 0<=result<=1:raise ValueError('Invalid prediction.')
    return result


@lru_cache(maxsize=2)
def load_artifact(path,size,mtime):
    # File state is part of cache identity; only operator-selected local files.
    def reject_constant(_):raise ValueError('Non-finite JSON number.')
    return validate_artifact(json.loads(Path(path).read_text(encoding='utf8'),parse_constant=reject_constant))


def predict(signals,*,path=None,allow_synthetic=None,window_end=None,membership_ends_at=None,membership_already_renewed=False):
    vector=features(signals)
    if vector is None:return RiskPrediction(None,None,'INSUFFICIENT_DATA')
    path=path or os.environ.get('ENGAGEMENT_MODEL_FILE')
    if not path:return RiskPrediction(None,None,'RULES_ONLY')
    try:
        file=Path(path).resolve(strict=True);stat=file.stat()
        if not file.is_file() or not 0<stat.st_size<=20_000_000:raise ValueError('Invalid model file.')
        artifact=load_artifact(str(file),stat.st_size,stat.st_mtime_ns)
        allow=allow_synthetic if allow_synthetic is not None else os.environ.get('ENGAGEMENT_ALLOW_SYNTHETIC_MODEL')=='true'
        if artifact['synthetic_only'] and (not allow or os.environ.get('AI_ENVIRONMENT','').lower()=='production'):
            return RiskPrediction(None,None,'MODEL_UNAVAILABLE')
        if artifact.get('prediction_target')==RENEWAL_TARGET and not eligible_for_renewal_prediction(window_end,membership_ends_at,membership_already_renewed):
            return RiskPrediction(None,None,'RULES_ONLY')
        p=probability(artifact,vector)
        return RiskPrediction(round(p,8),artifact['model_version'],'DEMO_PREDICTED' if artifact['synthetic_only'] else 'PREDICTED')
    except (OSError,ValueError,KeyError,TypeError,OverflowError,RecursionError):
        return RiskPrediction(None,None,'MODEL_UNAVAILABLE')
