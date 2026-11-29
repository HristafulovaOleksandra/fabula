import io
import os
import threading
from pathlib import Path

import soundfile
from fastapi import FastAPI, HTTPException, Response
from kokoro_onnx import Kokoro
from pydantic import BaseModel, Field

MODEL_DIR = Path(os.environ.get("FABULA_TTS_DIR", "/models"))
MODEL_FILE = "kokoro-v1.0.int8.onnx"
VOICES_FILE = "voices-v1.0.bin"
MAX_TEXT_LENGTH = 1200

kokoro = Kokoro(str(MODEL_DIR / MODEL_FILE), str(MODEL_DIR / VOICES_FILE))
available_voices = set(kokoro.get_voices())
lock = threading.Lock()
app = FastAPI(title="Fabula TTS")


class SpeakRequest(BaseModel):
    text: str = Field(min_length=1, max_length=MAX_TEXT_LENGTH)
    voice: str
    speed: float = Field(default=1.0, ge=0.5, le=1.5)


def language_of(voice: str) -> str:
    return "en-gb" if voice.startswith("b") else "en-us"


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "model": f"Kokoro-82M ({MODEL_FILE})", "voices": sorted(available_voices)}


@app.post("/speak")
def speak(request: SpeakRequest) -> Response:
    if request.voice not in available_voices:
        raise HTTPException(status_code=422, detail="Unknown voice")
    text = " ".join(request.text.split())
    with lock:
        samples, sample_rate = kokoro.create(text, voice=request.voice, speed=request.speed, lang=language_of(request.voice))
    buffer = io.BytesIO()
    soundfile.write(buffer, samples, sample_rate, format="MP3")
    return Response(content=buffer.getvalue(), media_type="audio/mpeg")
