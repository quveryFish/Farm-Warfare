// Озвучка Shorts: рядок -> out/NN_голос.wav
import { KokoroTTS } from "kokoro-js";
const lines = [
  "This cow... is not a cow.",
  "It's a player. With a shotgun!",
  "This is Farm Warfare. Everyone hides as an animal, among the real ones.",
  "Chickens throw exploding eggs.",
  "Cows blast you with milk.",
  "And the hedgehog? He's a bowling ball.",
  "Fight with rifles, crossbows, pitchforks... or a frying pan!",
  "Get ten kills in one life, and you come back... as a whale.",
  "And when you win? You dance.",
  "So... which animal would you be?"];
const tts = await KokoroTTS.from_pretrained("onnx-community/Kokoro-82M-v1.0-ONNX", { dtype: "q8", device: "cpu" });
for (const voice of process.argv.slice(2)) for (let i = 0; i < lines.length; i++) {
  const a = await tts.generate(lines[i], { voice, speed: 1.1 });
  await a.save(`out/${String(i).padStart(2, "0")}_${voice}.wav`);
  console.log(voice, i, (a.audio.length / a.sampling_rate).toFixed(2), a.sampling_rate);
}
