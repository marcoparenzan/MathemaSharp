# Copyright (c) 2026 Marco Parenzan
# Licensed under the MIT License. See the LICENSE file in the project root.
"""Reference predictions of scikit-learn 1.5.2 and XGBoost 2.1.3 for MathemaSharp.Learning.

Run from the MathemaSharp folder: python ops/GenerateBoostingOracle.py
Prerequisites (external, never used by the tests): the two packages under D:\\Dev\\BuildArtifacts\\tools.
The features are multiples of 1/1024, exact in binary32, because both libraries store features in single precision.
"""
import json
import os
import pathlib
import sys

tools = pathlib.Path(os.environ.get('SCIENCE_TOOLS_PATH', r'D:\Dev\BuildArtifacts\tools'))
sys.path[:0] = [str(tools / 'scikit-learn-1.5.2'), str(tools / 'xgboost-2.1.3')]
import numpy as np
import sklearn
import xgboost as xgb
from sklearn.ensemble import GradientBoostingRegressor
from sklearn.tree import DecisionTreeRegressor
if sklearn.__version__ != '1.5.2' or xgb.__version__ != '2.1.3':
    raise RuntimeError('Pinned scikit-learn 1.5.2 and XGBoost 2.1.3 required.')

rng = np.random.default_rng(20261212)
N, M = 240, 120


def features(n):
    return rng.integers(-2048, 2049, size=(n, 4)) / 1024.0


def signal(x):
    return np.sin(2 * x[:, 0]) + x[:, 1] * x[:, 2] + np.where(x[:, 3] > 0.5, 1.5, 0.0)


# The thresholds are midpoints, multiples of 1/2048. The test rows are shifted off that grid because a value equal to a threshold
# goes left in scikit-learn and MathemaSharp (x <= threshold) and right in XGBoost (x < threshold).
x, t = features(N), features(M) + 1 / 4096
y = np.round(signal(x) + 0.3 * rng.standard_normal(N), 6)
label = (y > 0.5).astype(float)
xm, tm = x.copy(), t.copy()
xm[rng.random(x.shape) < 0.15] = np.nan
tm[rng.random(t.shape) < 0.15] = np.nan
cases = []


def add(name, source, loss, prediction, tolerance, **options):
    cases.append(dict(name=name, source=source, loss=loss, tolerance=tolerance, options=options,
                      prediction=[float(v) for v in prediction]))


for depth, leaf in [(3, 5), (6, 8)]:
    m = DecisionTreeRegressor(max_depth=depth, min_samples_leaf=leaf, random_state=0).fit(x, y)
    add(f'tree-d{depth}', 'sklearn', 'Tree', m.predict(t), 1e-12, depth=depth, minLeaf=leaf)

m = GradientBoostingRegressor(n_estimators=40, learning_rate=0.1, max_depth=3, min_samples_leaf=5,
                              criterion='squared_error', random_state=0).fit(x, y)
add('squared', 'sklearn', 'SquaredError', m.predict(t), 1e-10, depth=3, minLeaf=5, rounds=40, eta=0.1)

for q in (0.1, 0.9):
    m = GradientBoostingRegressor(loss='quantile', alpha=q, n_estimators=1, learning_rate=1.0, max_depth=2,
                                  min_samples_leaf=20, criterion='squared_error', random_state=0).fit(x, y)
    add(f'quantile-{q}', 'sklearn', 'Quantile', m.predict(t), 1e-10, depth=2, minLeaf=20, rounds=1, eta=1.0, level=q)


def boost(name, loss, xs, ts, target, rounds, **p):
    params = {'tree_method': 'exact', 'nthread': 1, 'seed': 0, 'base_score': 0.5 if loss == 'Logistic' else 0.0,
              'objective': 'binary:logistic' if loss == 'Logistic' else 'reg:squarederror',
              'max_depth': p['depth'], 'eta': p['eta'], 'gamma': p.get('gamma', 0.0),
              'min_child_weight': p['minWeight'], 'lambda': p['l2'], 'alpha': 0.0}
    b = xgb.train(params, xgb.DMatrix(xs, label=target), num_boost_round=rounds)
    # XGBoost computes in binary32
    add(name, 'xgboost', loss, b.predict(xgb.DMatrix(ts)), 2e-5, rounds=rounds, initial=0.0, missing=xs is xm, **p)


boost('xgb-squared', 'SquaredError', x, t, y, 30, depth=4, eta=0.2, l2=1.0, minWeight=4.0)
boost('xgb-gamma', 'SquaredError', x, t, y, 30, depth=5, eta=0.2, l2=2.0, minWeight=4.0, gamma=1.5)
boost('xgb-logistic', 'Logistic', x, t, label, 30, depth=3, eta=0.2, l2=1.0, minWeight=2.0)
# at least 12 rows per leaf: with 4, one node of tree 10 has two features that cut its 10 rows identically (gain 1.18208),
# and the last bit of the sums, not the algorithm, chooses between them
boost('xgb-missing', 'SquaredError', xm, tm, y, 30, depth=4, eta=0.2, l2=1.0, minWeight=12.0)
boost('xgb-logistic-missing', 'Logistic', xm, tm, label, 20, depth=3, eta=0.2, l2=1.0, minWeight=2.0)


def table(a):
    return [[None if np.isnan(v) else float(v) for v in row] for row in a]


document = dict(generator='ops/GenerateBoostingOracle.py', sklearn=sklearn.__version__, xgboost=xgb.__version__, numpy=np.__version__,
                x=table(x), test=table(t), xMissing=table(xm), testMissing=table(tm), y=[float(v) for v in y],
                label=[float(v) for v in label], cases=cases)
path = pathlib.Path('src/tests/MathemaSharp.Learning.Tests/Fixtures/boosting-oracle.json')
path.parent.mkdir(parents=True, exist_ok=True)
path.write_text(json.dumps(document, separators=(',', ':')) + '\n', encoding='utf-8', newline='\n')
print(len(cases), 'cases,', path.stat().st_size, 'bytes')
