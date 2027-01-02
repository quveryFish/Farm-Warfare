# Монтує трейлер у Blender: blender -b --factory-startup -P edit.py -- <кадри> <написи> <звук.wav> <out.mp4> [відсоток розміру]
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cut import CUTS, TITLES, FLASHES, LENGTH, FPS
args = sys.argv[sys.argv.index("--") + 1:]; frames, titles, sound, out = args[:4]
s = bpy.context.scene; r = s.render; f = lambda t: round(t * FPS) + 1
r.fps = FPS; r.resolution_x, r.resolution_y = 1920, 1080; r.resolution_percentage = int(args[4]) if len(args) > 4 else 100
s.frame_start = 1; s.frame_end = round(LENGTH * FPS); s.view_settings.view_transform = "Standard"; s.sequencer_colorspace_settings.name = "sRGB"
q = s.sequence_editor_create().sequences

for start, shot, off, dur, _ in CUTS:
    d = os.path.join(frames, shot); names = sorted(n for n in os.listdir(d) if n.endswith(".jpg"))[round(off * FPS):round((off + dur) * FPS)]
    assert len(names) == round(dur * FPS), (shot, len(names))
    strip = q.new_image(shot, os.path.join(d, names[0]), 1, f(start))
    for n in names[1:]: strip.elements.append(n)
    strip.frame_final_end = f(start + dur)
def key(o, prop, *points):
    for t, v in points: setattr(o, prop, v); o.keyframe_insert(prop, frame=t)
for start, end, name in TITLES:
    t = q.new_image("t_" + name, os.path.join(titles, name + ".png"), 3, f(start), fit_method="ORIGINAL"); t.frame_final_end = f(end); t.blend_type = "ALPHA_OVER"
    quiet = start < 12; a, b = f(start), f(end)
    if quiet: key(t, "blend_alpha", (a, 0.0), (a + 18, 1.0), (b - 18, 1.0), (b - 1, 0.0))
    else:
        # Напис «влітає» ударом: великий -> трохи менший -> звичайний; масштаб від центра рядка, а не кадру
        # (точку опори не чіпаємо: Blender разом із нею зсуває й саму картинку)
        beat = ((a, 1.5), (a + 7, .96), (a + 12, 1.0), (b, 1.03)); low = 0 if name == "logo" else -400
        for p in ("scale_x", "scale_y"): key(t.transform, p, *beat)
        key(t.transform, "offset_y", *((at, low * (1 - k)) for at, k in beat))
        key(t, "blend_alpha", (a, 0.0), (a + 4, 1.0))
        if name == "logo": key(t, "blend_alpha", (b - 30, 1.0))
def cover(name, color, channel, a, b, *points):
    c = q.new_effect(name, "COLOR", channel, frame_start=a, frame_end=b); c.color = color; c.blend_type = "ALPHA_OVER"; key(c, "blend_alpha", *points)
for i, (t, d, a) in enumerate(FLASHES): cover(f"flash{i}", (1, 1, 1), 4, f(t), f(t + d), (f(t), a), (f(t + d) - 1, 0.0))
cover("in", (0, 0, 0), 5, 1, f(.8), (1, 1.0), (f(.8) - 1, 0.0)); cover("out", (0, 0, 0), 5, f(LENGTH - .7), f(LENGTH), (f(LENGTH - .7), 0.0), (f(LENGTH) - 1, 1.0))
q.new_sound("sound", sound, 6, 1)
i = r.image_settings; i.file_format = "FFMPEG"; m = r.ffmpeg; m.format = "MPEG4"; m.codec = "H264"; m.constant_rate_factor = "NONE"; m.video_bitrate = 14000; m.maxrate = 20000; m.buffersize = 28000; m.ffmpeg_preset = "GOOD"; m.gopsize = 60
m.audio_codec = "AAC"; m.audio_bitrate = 256; m.audio_mixrate = 48000; m.audio_channels = "STEREO"
r.filepath = out; bpy.ops.render.render(animation=True); print("TRAILER DONE")
