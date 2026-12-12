# Copyright (c) 2026 Marco Parenzan
# Licensed under the MIT License. See the LICENSE file in the project root.
"""Reference values and gradients of PyTorch 2.5.1 (binary64, CPU) for MathemaSharp.Neural.

Run from the MathemaSharp folder: python ops/GenerateNeuralOracle.py
Prerequisite (external, never used by the tests): torch under D:\\Dev\\BuildArtifacts\\tools\\torch-cpu.
For every operation the scalar is sum(output * weight), with a random fixed weight.
"""
import json
import os
import pathlib
import sys

tools = pathlib.Path(os.environ.get('SCIENCE_TOOLS_PATH', r'D:\Dev\BuildArtifacts\tools'))
sys.path.insert(0, str(tools / 'torch-cpu'))
import torch
import torch.nn.functional as F
if not torch.__version__.startswith('2.5.1'):
    raise RuntimeError('Pinned torch 2.5.1 required.')
torch.set_default_dtype(torch.float64)
torch.manual_seed(20261212)
torch.set_num_threads(1)


def tensor(t):
    return dict(shape=list(t.shape), data=t.detach().reshape(-1).tolist())


cases = []


def case(name, inputs, fn, **args):
    leaves = [x.clone().requires_grad_(True) for x in inputs]
    out = fn(*leaves)
    weight = torch.rand(out.shape) * 2 - 1
    (out * weight).sum().backward()
    cases.append(dict(name=name, args=args, inputs=[tensor(x) for x in inputs], weight=tensor(weight),
                      output=tensor(out), grads=[tensor(x.grad) for x in leaves]))


r = torch.randn
case('add', [r(3, 4), r(4)], lambda a, b: a + b)
case('subtract', [r(2, 3), r(1)], lambda a, b: a - b)
case('multiply', [r(2, 3, 4), r(3, 4)], lambda a, b: a * b)
case('matmul', [r(3, 4), r(4, 5)], lambda a, b: a @ b)
case('matmul-shared', [r(2, 3, 4), r(4, 2)], lambda a, b: a @ b)
case('matmul-batched', [r(2, 3, 4), r(2, 4, 5)], lambda a, b: a @ b)
case('relu', [r(3, 5)], torch.relu)
case('tanh', [r(3, 5)], torch.tanh)
case('sigmoid', [r(3, 5)], torch.sigmoid)
case('exp', [r(3, 5)], torch.exp)
case('log', [r(3, 5).abs() + 0.1], torch.log)
case('gelu', [r(3, 5) * 2], lambda a: F.gelu(a, approximate='tanh'))
case('softmax', [r(3, 5) * 3], lambda a: torch.softmax(a, -1))
mask = torch.triu(torch.ones(4, 4), 1).bool()
case('softmax-causal', [r(2, 4, 4) * 3], lambda a: torch.softmax(a.masked_fill(mask, float('-inf')), -1))
case('logsoftmax', [r(3, 5) * 3], lambda a: torch.log_softmax(a, -1))
targets = [1, 0, 3, 2]
case('crossentropy', [r(4, 5) * 2], lambda a: F.cross_entropy(a, torch.tensor(targets)).reshape(1), targets=targets)
case('layernorm', [r(3, 2, 6) * 2 + 1, r(6), r(6)], lambda a, g, b: F.layer_norm(a, (6,), g, b))
case('conv2d', [r(2, 3, 6, 5), r(4, 3, 3, 3), r(4)], lambda a, w, b: F.conv2d(a, w, b), stride=1, padding=0)
case('conv2d-stride-padding', [r(2, 2, 7, 6), r(3, 2, 3, 2), r(3)], lambda a, w, b: F.conv2d(a, w, b, stride=2, padding=1), stride=2, padding=1)
case('maxpool2d', [r(2, 3, 5, 6)], lambda a: F.max_pool2d(a, 2), size=2)
case('permute', [r(2, 3, 4, 5)], lambda a: a.permute(2, 0, 3, 1).reshape(8, 15), axes=[2, 0, 3, 1], shape=[8, 15])
rows = [2, 0, 2, 4]
case('rows', [r(5, 3)], lambda a: a[torch.tensor(rows)], rows=rows)
case('mse', [r(3, 4), r(3, 4)], lambda a, b: F.mse_loss(a, b).reshape(1))
case('mean', [r(3, 4)], lambda a: a.mean().reshape(1))


def optimizer(name, make, **args):
    x, y = r(8, 3), r(8, 2)
    w0, b0 = r(3, 2), r(2)
    w, b = w0.clone().requires_grad_(True), b0.clone().requires_grad_(True)
    opt = make([w, b])
    for _ in range(12):
        opt.zero_grad()
        F.mse_loss(x @ w + b, y).backward()
        opt.step()
    cases.append(dict(name=name, args=args, inputs=[tensor(x), tensor(y), tensor(w0), tensor(b0)], grads=[tensor(w), tensor(b)]))


optimizer('adam', lambda p: torch.optim.Adam(p, lr=0.05), rate=0.05, steps=12)
optimizer('sgd-momentum', lambda p: torch.optim.SGD(p, lr=0.1, momentum=0.9), rate=0.1, momentum=0.9, steps=12)

# broadcasting of both operands, and of the batch dimensions of a product; appended last so that the values above do not move
case('add-broadcast-both', [r(2, 1, 4), r(3, 1)], lambda a, b: a + b)
case('subtract-broadcast-left', [r(4), r(3, 4)], lambda a, b: a - b)
case('multiply-broadcast-both', [r(3, 1), r(1, 4)], lambda a, b: a * b)
case('matmul-broadcast', [r(2, 1, 3, 4), r(3, 4, 5)], lambda a, b: a @ b)

path = pathlib.Path('src/tests/MathemaSharp.Neural.Tests/Fixtures/neural-oracle.json')
path.parent.mkdir(parents=True, exist_ok=True)
path.write_text(json.dumps(dict(generator='ops/GenerateNeuralOracle.py', torch=torch.__version__, cases=cases), separators=(',', ':')) + '\n',
                encoding='utf-8', newline='\n')
print(len(cases), 'cases,', path.stat().st_size, 'bytes')
