
import os
import json
import torch
from transformers import AutoModelForSequenceClassification, AutoTokenizer

model_id = 'sismetanin/rubert-ru-sentiment-rureviews'
output_dir = r'/Users/popovandrej/Desktop/ITServer/ReviewInsight/SentimentApi/Data/OnnxSentiment'
max_length = 128
os.makedirs(output_dir, exist_ok=True)

print(f'Скачивание модели: {model_id}')
tokenizer = AutoTokenizer.from_pretrained(model_id)
model = AutoModelForSequenceClassification.from_pretrained(model_id)
model.eval()

print('Конвертация в ONNX...')
dummy_input = tokenizer(
    'тест',
    return_tensors='pt',
    padding='max_length',
    truncation=True,
    max_length=max_length
)

model_inputs = []
input_names = []
dynamic_axes = {}

for input_name in ['input_ids', 'attention_mask', 'token_type_ids']:
    if input_name in dummy_input:
        model_inputs.append(dummy_input[input_name])
        input_names.append(input_name)
        dynamic_axes[input_name] = {0: 'batch_size', 1: 'sequence_length'}

output_names = ['logits']
dynamic_axes['logits'] = {0: 'batch_size'}

torch.onnx.export(
    model,
    tuple(model_inputs),
    os.path.join(output_dir, 'model.onnx'),
    input_names=input_names,
    output_names=output_names,
    dynamic_axes=dynamic_axes,
    opset_version=14,
    do_constant_folding=True
)

tokenizer.save_pretrained(output_dir)
model.config.save_pretrained(output_dir)

metadata = {
    'modelId': model_id,
    'maxSequenceLength': max_length,
    'labels': model.config.id2label,
    'inputNames': input_names
}

with open(os.path.join(output_dir, 'export-metadata.json'), 'w', encoding='utf-8') as f:
    json.dump(metadata, f, ensure_ascii=False, indent=2)

print('ONNX модель и tokenizer сохранены.')
