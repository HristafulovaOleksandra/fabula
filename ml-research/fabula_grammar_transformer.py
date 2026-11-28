import numpy as np
import torch
from torch import nn
from transformers import AutoModel, get_linear_schedule_with_warmup


class GrammarTagger(nn.Module):
    def __init__(self, model_name: str, n_tags: int, dropout: float = 0.1):
        super().__init__()
        self.encoder = AutoModel.from_pretrained(model_name)
        self.classifier = nn.Sequential(nn.Dropout(dropout), nn.Linear(self.encoder.config.hidden_size, n_tags))

    def forward(self, input_ids: torch.Tensor, attention_mask: torch.Tensor) -> torch.Tensor:
        return self.classifier(self.encoder(input_ids=input_ids, attention_mask=attention_mask).last_hidden_state[:, 0])


def autocast(device: torch.device):
    return torch.autocast(device_type="cuda", dtype=torch.float16, enabled=device.type == "cuda")


def batches(size: int, batch_size: int, shuffle: bool, generator: torch.Generator | None = None):
    order = torch.randperm(size, generator=generator) if shuffle else torch.arange(size)
    for start in range(0, size, batch_size):
        yield order[start:start + batch_size]


@torch.no_grad()
def predict_probabilities(model: GrammarTagger, input_ids, attention_mask, device, batch_size: int = 128) -> np.ndarray:
    model.eval()
    outputs = []
    for index in batches(len(input_ids), batch_size, shuffle=False):
        with autocast(device):
            logits = model(input_ids[index].to(device), attention_mask[index].to(device))
        outputs.append(torch.sigmoid(logits.float()).cpu())
    return torch.cat(outputs).numpy()


def train_tagger(model: GrammarTagger, train_inputs: dict, train_labels: np.ndarray, val_inputs: dict, score_fn, device: torch.device,
                 epochs: int, learning_rate: float, batch_size: int, seed: int, warmup_ratio: float = 0.1, weight_decay: float = 0.01):
    model.to(device)
    generator = torch.Generator().manual_seed(seed)
    labels = torch.tensor(train_labels, dtype=torch.float32)
    steps_per_epoch = (len(labels) + batch_size - 1) // batch_size
    optimizer = torch.optim.AdamW(model.parameters(), lr=learning_rate, weight_decay=weight_decay)
    scheduler = get_linear_schedule_with_warmup(optimizer, int(warmup_ratio * steps_per_epoch * epochs), steps_per_epoch * epochs)
    scaler = torch.amp.GradScaler("cuda", enabled=device.type == "cuda")
    loss_fn = nn.BCEWithLogitsLoss()
    best_score, best_state, history = -1.0, None, []
    for epoch in range(1, epochs + 1):
        model.train()
        total_loss = 0.0
        for index in batches(len(labels), batch_size, shuffle=True, generator=generator):
            optimizer.zero_grad(set_to_none=True)
            with autocast(device):
                logits = model(train_inputs["input_ids"][index].to(device), train_inputs["attention_mask"][index].to(device))
                loss = loss_fn(logits.float(), labels[index].to(device))
            scaler.scale(loss).backward()
            scaler.unscale_(optimizer)
            nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            scaler.step(optimizer)
            scaler.update()
            scheduler.step()
            total_loss += loss.item() * len(index)
        probabilities = predict_probabilities(model, val_inputs["input_ids"], val_inputs["attention_mask"], device)
        score = score_fn(probabilities >= 0.5)
        history.append({"epoch": epoch, "train_loss": total_loss / len(labels), "val_macro_f1": score})
        if score > best_score:
            best_score = score
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
    model.load_state_dict(best_state)
    return model, history


def export_state(model: GrammarTagger) -> dict:
    return {key: (value.detach().cpu().half() if value.is_floating_point() else value.detach().cpu()) for key, value in model.state_dict().items()}
