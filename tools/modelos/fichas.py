# Escreve fichas.json: cada modelo ja testado, do catalogo ou candidato, com o que a pagina dele diz (tamanho, impressao, versao da pagina, licenca).
# python fichas.py            Le so a pagina do Hugging Face; nao baixa modelo nenhum.
import json, os, re, urllib.request
AQUI = os.path.dirname(os.path.abspath(__file__)); MIT, AP = 'MIT', 'Apache 2.0'; LFM = 'LFM 1.0 (de graça até 10 milhões de dólares de receita por ano)'; MDW = 'OpenMDW 1.1'
# id: nome, fabricante, licenca, pagina, revisao (None: a de hoje), arquivos, oficial, papel, arquitetura
M = {
 'mage-4b': ('Mage-VL Cowork 4B', 'Microsoft', AP, 'ggml-org/Mage-VL-Cowork-GGUF', 'bd54c175044fb33eeb70fbb58242233c61f6a390', ['Mage-VL-Cowork-Q4_K_M.gguf', 'mmproj-Mage-VL-Cowork-Q8_0.gguf'], True, 'testado'),
 'fara-4b': ('Fara 1.5 4B', 'Microsoft', MIT, 'bartowski/Fara1.5-4B-GGUF', 'b97f335231e01efbbad37bb89b5310340fc10735', ['Fara1.5-4B-Q4_K_M.gguf', 'mmproj-Fara1.5-4B-f16.gguf'], 'provado igual ao original da Microsoft', 'testado'),
 'qwen3.5-4b': ('Qwen3.5 4B', 'Alibaba', AP, 'ggml-org/Qwen3.5-4B-GGUF', '8d43d974efc48399cb58957ad49c8b26bf5a109c', ['Qwen3.5-4B-Q4_K_M.gguf', 'mmproj-Qwen3.5-4B-Q8_0.gguf'], True, 'testado'),
 'holo-4b': ('Holo 3.1 4B', 'H Company', AP, 'mradermacher/Holo-3.1-4B-GGUF', None, ['Holo-3.1-4B.Q4_K_M.gguf', 'Holo-3.1-4B.mmproj-Q8_0.gguf'], False, 'testado'),
 'guiowl-4b': ('GUI-Owl 1.5 4B', 'Alibaba (mPLUG)', MIT, 'mradermacher/GUI-Owl-1.5-4B-Instruct-GGUF', None, ['GUI-Owl-1.5-4B-Instruct.Q4_K_M.gguf', 'GUI-Owl-1.5-4B-Instruct.mmproj-Q8_0.gguf'], False, 'testado'),
 'venus-9b': ('UI-Venus 2 9B', 'inclusionAI', AP, 'bartowski/UI-Venus-2-9B-GGUF', None, ['UI-Venus-2-9B-IQ3_M.gguf', 'mmproj-UI-Venus-2-9B-f16.gguf'], False, 'testado'),
 'qwen3.5-9b': ('Qwen3.5 9B', 'Alibaba', AP, 'unsloth/Qwen3.5-9B-GGUF', None, ['Qwen3.5-9B-Q3_K_M.gguf', 'mmproj-F16.gguf'], False, 'testado'),
 'flux2-klein-4b': ('FLUX.2 klein 4B', 'Black Forest Labs', AP, 'unsloth/FLUX.2-klein-4B-GGUF', 'a09d5bb51ac4000ccd9643d10e9db3ed14200508', ['flux-2-klein-4b-Q4_K_M.gguf'], False, 'testado'),
 'qwen3-1.7b': ('Qwen3 1.7B', 'Alibaba', AP, 'Qwen/Qwen3-1.7B-GGUF', '90862c4b9d2787eaed51d12237eafdfe7c5f6077', ['Qwen3-1.7B-Q8_0.gguf'], True, 'catálogo'),
 'ministral-3b': ('Ministral 3 3B', 'Mistral', AP, 'mistralai/Ministral-3-3B-Instruct-2512-GGUF', 'eb599d408350ea2bb60452cb86be7c7b2fc28227', ['Ministral-3-3B-Instruct-2512-Q4_K_M.gguf', 'Ministral-3-3B-Instruct-2512-BF16-mmproj.gguf'], True, 'catálogo'),
 'granite-3b': ('Granite 4.2 3B', 'IBM', AP, 'ibm-granite/granite-4.2-3b-GGUF', 'c40945d71cd90f249a56985e8155551a9188dc30', ['granite-4.2-3b-Q4_K_M.gguf'], True, 'catálogo'),
 'gemma4-e2b': ('Gemma 4 E2B', 'Google', AP, 'google/gemma-4-E2B-it-qat-q4_0-gguf', '675cff42a74c774d6cb76f76d8eacb49b48c9b93', ['gemma-4-E2B_q4_0-it.gguf', 'gemma-4-E2B-it-mmproj.gguf'], True, 'catálogo'),
 'gemma4-e4b': ('Gemma 4 E4B', 'Google', AP, 'google/gemma-4-E4B-it-qat-q4_0-gguf', '4b4a2c1d584be7264f87aac328a1bc739ce81b6c', ['gemma-4-E4B_q4_0-it.gguf', 'gemma-4-E4B-it-mmproj.gguf'], True, 'catálogo'),
 'qwen3-8b': ('Qwen3 8B', 'Alibaba', AP, 'Qwen/Qwen3-8B-GGUF', '7c41481f57cb95916b40956ab2f0b139b296d974', ['Qwen3-8B-Q4_K_M.gguf'], True, 'catálogo'),
 'ministral-8b': ('Ministral 3 8B', 'Mistral', AP, 'mistralai/Ministral-3-8B-Instruct-2512-GGUF', '0102285ad796bd99af90f58de616092e5630e970', ['Ministral-3-8B-Instruct-2512-Q4_K_M.gguf', 'Ministral-3-8B-Instruct-2512-BF16-mmproj.gguf'], True, 'catálogo'),
 'granite-8b': ('Granite 4.2 8B', 'IBM', AP, 'ibm-granite/granite-4.2-8b-GGUF', '40810e10af3567962da08f06a982d795f4238bd5', ['granite-4.2-8b-Q4_K_M.gguf'], True, 'catálogo'),
 'gemma4-12b': ('Gemma 4 12B', 'Google', AP, 'google/gemma-4-12B-it-qat-q4_0-gguf', '29d097773436b69ff9feafd636ab4cf873786537', ['gemma-4-12b-it-qat-q4_0.gguf', 'mmproj-gemma-4-12b-it-qat-q4_0.gguf'], True, 'catálogo'),
 'gpt-oss-20b': ('gpt-oss 20B', 'OpenAI', AP, 'ggml-org/gpt-oss-20b-GGUF', '41e8a94d15d62070b36cf4553a0250717ecf46b8', ['gpt-oss-20b-MXFP4.gguf'], True, 'catálogo'),
 'lfm3-1.7b': ('LFM3 1.7B', 'Liquid AI', LFM, 'LiquidAI/LFM3-1.7B-GGUF', None, ['LFM3-1.7B-Q4_K_M.gguf'], True, 'candidato'),
 'lfm3-vl-2b': ('LFM3 VL 2B', 'Liquid AI', LFM, 'LiquidAI/LFM3-VL-2B-GGUF', None, ['LFM3-VL-2B-Q4_K_M.gguf', 'mmproj-LFM3-VL-2B-Q8_0.gguf'], True, 'candidato'),
 'granite-vision-4b': ('Granite Vision 5.0 4B', 'IBM', AP, 'ibm-granite/granite-vision-5.0-4b-GGUF', None, ['granite-vision-5.0-4b-Q4_K_M.gguf', 'mmproj-model-bf16.gguf'], True, 'candidato'),
 'qwen3-vl-4b': ('Qwen3-VL 4B', 'Alibaba', AP, 'Qwen/Qwen3-VL-4B-Instruct-GGUF', None, ['Qwen3VL-4B-Instruct-Q4_K_M.gguf', 'mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf'], True, 'candidato'),
 'bolt-e2b': ('Nemotron 3.5 Bolt E2B', 'NVIDIA', MDW, 'nvidia/NVIDIA-Nemotron-3.5-Bolt-E2B-2GB', None, ['Nemotron-3.5-Bolt-E2B-Q4_K_M.gguf', 'mmproj-e2b-bf16.gguf'], True, 'candidato'),
 'bolt-e4b': ('Nemotron 3.5 Bolt E4B', 'NVIDIA', MDW, 'nvidia/NVIDIA-Nemotron-3.5-Bolt-E4B-4GB', None, ['Nemotron-3.5-Bolt-E4B-Q4_K_M.gguf', 'Nemotron-3.5-Bolt-E4B-mmproj-BF16.gguf'], True, 'candidato'),
 'qwen3-vl-8b': ('Qwen3-VL 8B', 'Alibaba', AP, 'Qwen/Qwen3-VL-8B-Instruct-GGUF', None, ['Qwen3VL-8B-Instruct-Q4_K_M.gguf', 'mmproj-Qwen3VL-8B-Instruct-Q8_0.gguf'], True, 'candidato'),
 'ministral-14b': ('Ministral 3 14B', 'Mistral', AP, 'mistralai/Ministral-3-14B-Instruct-2512-GGUF', None, ['Ministral-3-14B-Instruct-2512-Q4_K_M.gguf', 'Ministral-3-14B-Instruct-2512-BF16-mmproj.gguf'], True, 'candidato'),
 'gemma4-26b': ('Gemma 4 26B A4B', 'Google', AP, 'google/gemma-4-26B-A4B-it-qat-q4_0-gguf', None, ['gemma-4-26B_q4_0-it.gguf', 'gemma-4-26B-it-mmproj.gguf'], True, 'candidato'),
}
def le(u): return json.load(urllib.request.urlopen(urllib.request.Request(u, headers={'User-Agent': 'curl/8'}), timeout=60))
o = {'gemini': dict(nome='Gemini', fabricante='Google', licenca='serviço', fonte='na internet', oficial=True, onde='nuvem', papel='testado', aviso='a conta gratis troca de modelo sozinha: a nota nao diz qual respondeu cada passo'),
     'claude-haiku-5.5': dict(nome='Claude Haiku 5.5', fabricante='Anthropic', licenca='serviço', fonte='na internet', oficial=True, onde='nuvem', papel='testado'),
     'z-image-turbo': dict(nome='Z-Image Turbo Q3_K_M', fabricante='Tongyi-MAI', licenca=AP, fonte='pagina nao anotada', oficial=False, papel='testado', aviso='o arquivo ja foi apagado, sem impressao guardada'),
     'bonsai-imagem': dict(nome='Bonsai (imagem)', fabricante='nao anotado', licenca='nao anotada', fonte='pagina nao anotada', oficial=False, papel='testado', aviso='o arquivo ja foi apagado, sem impressao guardada'),
     'nao-anotado': dict(nome='Modelo não anotado', fabricante='', licenca='', fonte='', oficial=False, papel='testado')}
for i, (nome, por, lic, rep, rev, arqs, oficial, papel) in M.items():
    d = le('https://huggingface.co/api/models/%s%s?blobs=true' % (rep, '/revision/' + rev if rev else '')); t = {s['rfilename']: s for s in d['siblings']}
    c = d.get('cardData') or {}; diz = c.get('license_name') or c.get('license')
    f = [dict(nome=a, bytes=t[a]['size'], sha256=t[a]['lfs']['sha256']) for a in arqs]
    o[i] = dict(nome=nome, fabricante=por, licenca=lic, licenca_na_pagina=diz, fonte='https://huggingface.co/' + rep, revisao=d['sha'], oficial=oficial, papel=papel, arquivos=f, bytes=sum(x['bytes'] for x in f), portugues='pt' in (c.get('language') or []))
    print(i, d['sha'][:8], round(o[i]['bytes'] / 1e9, 2), diz, 'fechado!' if d.get('gated') else '')
for i in ('venus-9b', 'qwen3.5-9b'): o[i]['aviso'] = 'o arquivo testado ja foi apagado: a impressao e a que a pagina mostra hoje'
o['flux2-klein-4b']['aviso'] = 'usa tambem o Qwen3 4B, de 2,5 GB, para ler o pedido, e o VAE, de 168 MB'
open(os.path.join(AQUI, 'fichas.json'), 'w', encoding='utf-8', newline='\n').write(json.dumps(o, ensure_ascii=False, indent=1) + '\n')
