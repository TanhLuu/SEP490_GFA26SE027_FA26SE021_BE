"""QLoRA fine-tuning of Qwen2.5-3B-Instruct for one BizConnect AI function, then a merged FP16 copy for GGUF export.

The loss covers only the assistant answer; prompts are the production messages produced by each function's
dataset generator. Runs on one 8 GB GPU (4-bit base, LoRA r=16, gradient checkpointing). Standalone: it does not
import the service, so it can run in its own environment.

  python train_lora.py --data <dir>/train.jsonl --eval <dir>/eval.jsonl --out <dir>/run --epochs 1
"""
import argparse
import json
import math
import pathlib
import sys

import torch
from peft import LoraConfig, PeftModel, get_peft_model, prepare_model_for_kbit_training
from torch.utils.data import Dataset
from transformers import (AutoModelForCausalLM, AutoTokenizer, BitsAndBytesConfig, Trainer, TrainerCallback,
                          TrainingArguments, set_seed)

BASE = 'Qwen/Qwen2.5-3B-Instruct'  # the same weights Ollama serves as qwen2.5:3b


class ChatAnswers(Dataset):
    """Prompt = every message before the last; label = the last (assistant) message only."""

    def __init__(self, path, tokenizer, max_length):
        self.rows, self.skipped = [], 0
        for line in open(path, encoding='utf-8'):
            messages = json.loads(line)['messages']
            prompt = tokenizer.apply_chat_template(messages[:-1], tokenize=False, add_generation_prompt=True)
            answer = messages[-1]['content'] + '<|im_end|>\n'
            prompt_ids = tokenizer(prompt, add_special_tokens=False)['input_ids']
            answer_ids = tokenizer(answer, add_special_tokens=False)['input_ids']
            if len(prompt_ids) + len(answer_ids) > max_length:
                self.skipped += 1  # never truncate: a cut prompt teaches answers without their evidence
                continue
            self.rows.append((prompt_ids + answer_ids, [-100] * len(prompt_ids) + answer_ids))

    def __len__(self):
        return len(self.rows)

    def __getitem__(self, index):
        ids, labels = self.rows[index]
        return {'input_ids': ids, 'labels': labels}


def keep_awake():
    """Windows idle sleep resets the GPU driver and kills the run; hold it off while this process lives.
    The request ends with the process, so the machine's own power settings apply again afterwards."""
    if sys.platform == 'win32':
        import ctypes
        ctypes.windll.kernel32.SetThreadExecutionState(0x80000000 | 0x00000001)  # ES_CONTINUOUS | ES_SYSTEM_REQUIRED


class GpuPeak(TrainerCallback):
    """Prints the peak GPU memory since the previous log line, so a run that creeps toward the card's limit shows it.
    (The progress printer runs before user callbacks, so this is its own line rather than a field of the loss line.)"""

    def on_log(self, args, state, control, logs=None, **kwargs):
        if torch.cuda.is_available():
            print(json.dumps({'step': state.global_step,
                              'gpu_peak_gb': round(torch.cuda.max_memory_allocated() / 2**30, 2),
                              'gpu_reserved_gb': round(torch.cuda.memory_reserved() / 2**30, 2)}), flush=True)
            torch.cuda.reset_peak_memory_stats()


def collate(pad_id):
    """Right-padded batch that asks the model for logits only where the loss is taken.

    Prompts are ~1,600 tokens and answers ~150, and the vocabulary has ~152k entries, so full FP32 logits cost about
    1 GB per sample: the peak that overflowed an 8 GB card. Answers sit at the end of each row, so keeping the last
    `keep` positions (from the token before the first answer token) and the matching labels gives the identical loss.
    """
    def pack(batch):
        width = max(len(item['input_ids']) for item in batch)
        ids = torch.full((len(batch), width), pad_id, dtype=torch.long)
        labels = torch.full((len(batch), width), -100, dtype=torch.long)
        mask = torch.zeros((len(batch), width), dtype=torch.long)
        keep = 1
        for row, item in enumerate(batch):
            n = len(item['input_ids'])
            ids[row, :n] = torch.tensor(item['input_ids'])
            labels[row, :n] = torch.tensor(item['labels'])
            mask[row, :n] = 1
            first_answer = next(i for i, label in enumerate(item['labels']) if label != -100)
            keep = max(keep, width - first_answer + 1)
        # The model shifts labels itself: logits at position t are scored against the label at t + 1.
        return {'input_ids': ids, 'labels': labels[:, width - keep:], 'attention_mask': mask, 'logits_to_keep': keep}
    return pack


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--data', required=True)
    parser.add_argument('--eval')
    parser.add_argument('--out', required=True)
    parser.add_argument('--base', default=BASE)
    parser.add_argument('--epochs', type=float, default=1)
    parser.add_argument('--lr', type=float, default=2e-4)
    parser.add_argument('--rank', type=int, default=16)
    parser.add_argument('--max-length', type=int, default=3072)
    parser.add_argument('--accumulation', type=int, default=8)
    parser.add_argument('--seed', type=int, default=42)
    parser.add_argument('--resume', action='store_true', help='continue from the latest checkpoint in <out>/checkpoints')
    parser.add_argument('--gpu-memory-fraction', type=float, default=0.85,
                        help='cap PyTorch below the card size: on Windows an overflow spills into shared memory and '
                             'has crashed the display driver; the cap turns that into a plain out-of-memory error')
    parser.add_argument('--merge-only', action='store_true', help='skip training; merge <out>/adapter into <out>/merged')
    args = parser.parse_args()
    keep_awake()
    if args.merge_only:
        merge(args.base, pathlib.Path(args.out) / 'adapter', pathlib.Path(args.out))
        return
    torch.cuda.set_per_process_memory_fraction(args.gpu_memory_fraction, 0)
    set_seed(args.seed)
    out = pathlib.Path(args.out)

    tokenizer = AutoTokenizer.from_pretrained(args.base)
    train = ChatAnswers(args.data, tokenizer, args.max_length)
    evaluation = ChatAnswers(args.eval, tokenizer, args.max_length) if args.eval else None
    print(json.dumps({'train_rows': len(train), 'train_skipped_too_long': train.skipped,
                      'eval_rows': len(evaluation) if evaluation else 0}), flush=True)

    model = AutoModelForCausalLM.from_pretrained(args.base, device_map={'': 0}, torch_dtype=torch.bfloat16,
        quantization_config=BitsAndBytesConfig(load_in_4bit=True, bnb_4bit_quant_type='nf4',
                                               bnb_4bit_compute_dtype=torch.bfloat16, bnb_4bit_use_double_quant=True))
    model = prepare_model_for_kbit_training(model, use_gradient_checkpointing=True)
    model = get_peft_model(model, LoraConfig(r=args.rank, lora_alpha=2 * args.rank, lora_dropout=0.05, bias='none',
        task_type='CAUSAL_LM', target_modules=['q_proj', 'k_proj', 'v_proj', 'o_proj', 'gate_proj', 'up_proj', 'down_proj']))
    model.print_trainable_parameters()

    steps = math.ceil(len(train) * args.epochs / args.accumulation)
    trainer = Trainer(model=model, train_dataset=train, eval_dataset=evaluation, data_collator=collate(tokenizer.pad_token_id),
        args=TrainingArguments(output_dir=str(out / 'checkpoints'), num_train_epochs=args.epochs,
            per_device_train_batch_size=1, per_device_eval_batch_size=1, gradient_accumulation_steps=args.accumulation,
            learning_rate=args.lr, lr_scheduler_type='cosine', warmup_ratio=0.05, weight_decay=0.0,
            bf16=True, logging_steps=5, save_strategy='steps', save_steps=25, save_total_limit=2,
            eval_strategy='steps' if evaluation else 'no', eval_steps=max(25, steps // 4),
            gradient_checkpointing=True, gradient_checkpointing_kwargs={'use_reentrant': False},
            # Plain AdamW: LoRA has ~30M parameters, so its state is small; the paged 8-bit optimizer relies on CUDA
            # managed memory, which is poorly supported under Windows display drivers.
            optim='adamw_torch', report_to=[], dataloader_num_workers=0, remove_unused_columns=False),
        callbacks=[GpuPeak()])
    checkpoints = out / 'checkpoints'
    trainer.train(resume_from_checkpoint=args.resume and checkpoints.is_dir() and any(checkpoints.glob('checkpoint-*')))
    adapter = out / 'adapter'
    trainer.model.save_pretrained(adapter)
    tokenizer.save_pretrained(adapter)
    if evaluation:
        print(json.dumps({'final_eval': trainer.evaluate()}), flush=True)

    del model, trainer
    torch.cuda.empty_cache()
    merge(args.base, adapter, out)


def merge(base_path, adapter, out):
    """Merge the adapter into full-precision weights (not the 4-bit copy) so GGUF export keeps the base quality.

    Loaded plainly on the CPU: a `device_map` makes accelerate budget the free RAM and demand disk offload on a 16 GB
    machine, which merging cannot use. The FP16 base is ~6 GB, so this needs about that much free memory or swap."""
    base = AutoModelForCausalLM.from_pretrained(base_path, dtype=torch.float16, low_cpu_mem_usage=True)
    merged = PeftModel.from_pretrained(base, adapter).merge_and_unload()
    merged.save_pretrained(out / 'merged', safe_serialization=True)
    AutoTokenizer.from_pretrained(adapter).save_pretrained(out / 'merged')
    print(json.dumps({'adapter': str(adapter), 'merged': str(out / 'merged')}), flush=True)


if __name__ == '__main__':
    main()
