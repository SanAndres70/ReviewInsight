using System.Text;

namespace SentimentModelTrainer.Services;

public sealed class OnnxModelExporter
{
    public async Task ExportAsync(string pythonExecutable, string modelId, string outputDir, int maxSequenceLength)
    {
        Directory.CreateDirectory(outputDir);

        Console.WriteLine($"Экспорт модели {modelId} в ONNX...");

        var exportScript = $@"
import os
import json
import torch
from transformers import AutoModelForSequenceClassification, AutoTokenizer

model_id = '{modelId}'
output_dir = r'{outputDir}'
max_length = {maxSequenceLength}
os.makedirs(output_dir, exist_ok=True)

print(f'Скачивание модели: {{model_id}}')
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
dynamic_axes = {{}}

for input_name in ['input_ids', 'attention_mask', 'token_type_ids']:
    if input_name in dummy_input:
        model_inputs.append(dummy_input[input_name])
        input_names.append(input_name)
        dynamic_axes[input_name] = {{0: 'batch_size', 1: 'sequence_length'}}

output_names = ['logits']
dynamic_axes['logits'] = {{0: 'batch_size'}}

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

metadata = {{
    'modelId': model_id,
    'maxSequenceLength': max_length,
    'labels': model.config.id2label,
    'inputNames': input_names
}}

with open(os.path.join(output_dir, 'export-metadata.json'), 'w', encoding='utf-8') as f:
    json.dump(metadata, f, ensure_ascii=False, indent=2)

print('ONNX модель и tokenizer сохранены.')
";

        var scriptPath = Path.Combine(outputDir, "export_model.py");
        await File.WriteAllTextAsync(scriptPath, exportScript, Encoding.UTF8);

        var result = await ProcessRunner.RunAsync(pythonExecutable, scriptPath);
        Console.WriteLine(result.Output);

        if (!result.Success)
        {
            Console.WriteLine($"Ошибка экспорта: {result.Error}");
            throw new InvalidOperationException("Экспорт ONNX модели завершился с ошибкой.");
        }
    }
}
