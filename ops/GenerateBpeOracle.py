# Copyright (c) 2026 Marco Parenzan
# Licensed under the MIT License. See the LICENSE file in the project root.
"""Reference encodings of Hugging Face tokenizers 0.21.0 for MathemaSharp.Learning.BpeTokenizer.

Run from the MathemaSharp folder: python ops/GenerateBpeOracle.py
Prerequisite (external, never used by the tests): tokenizers under D:\\Dev\\BuildArtifacts\\tools\\torch-cpu.
The reference library learns its own merges; both libraries then encode the same words with them.
"""
import json
import os
import pathlib
import sys

tools = pathlib.Path(os.environ.get('SCIENCE_TOOLS_PATH', r'D:\Dev\BuildArtifacts\tools'))
sys.path.insert(0, str(tools / 'torch-cpu'))
import tokenizers
from tokenizers import Tokenizer
from tokenizers.models import BPE
from tokenizers.pre_tokenizers import WhitespaceSplit
from tokenizers.trainers import BpeTrainer
if tokenizers.__version__ != '0.21.0':
    raise RuntimeError('Pinned tokenizers 0.21.0 required.')

corpus = """the unbelievable thing is that the believer believes the unbelievable
a readable book is a book that can be read and a reader reads readable books
low lower lowest new newer newest wide wider widest
the cat sat on the mat and the cats sat on the mats
able unable enable tables stable unstable comfortable uncomfortable
perché città così è più già può però università qualità
tokenization turns text into tokens and tokens into numbers
"""
words = ('unbelievable believable unreadable readability lowering newest widening the thecat mats uncomfortably '
         'tokenizer numbering città perché xyz qqq a b è zz9 reads readers stables enabler').split()

t = Tokenizer(BPE(unk_token='<unk>', end_of_word_suffix='</w>'))
t.pre_tokenizer = WhitespaceSplit()
trainer = BpeTrainer(vocab_size=180, min_frequency=2, special_tokens=['<unk>'], end_of_word_suffix='</w>', show_progress=False)
t.train_from_iterator(corpus.splitlines(), trainer)
model = json.loads(t.to_str())['model']
vocabulary = [token for token, _ in sorted(model['vocab'].items(), key=lambda p: p[1])]
merges = [m if isinstance(m, list) else m.split(' ') for m in model['merges']]
cases = [dict(word=w, ids=t.encode(w).ids) for w in words]

path = pathlib.Path('src/tests/MathemaSharp.Learning.Tests/Fixtures/bpe-oracle.json')
path.write_text(json.dumps(dict(generator='ops/GenerateBpeOracle.py', tokenizers=tokenizers.__version__, vocabulary=vocabulary,
                                merges=merges, cases=cases), ensure_ascii=False, separators=(',', ':')) + '\n', encoding='utf-8', newline='\n')
print(len(vocabulary), 'tokens,', len(merges), 'merges,', len(cases), 'words')
