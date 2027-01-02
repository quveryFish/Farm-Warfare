# Монтує Shorts у Blender: blender -b --factory-startup -P short_edit.py -- <кадри> <написи> <звук.wav> <out.mp4> [відсоток розміру]
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from short_cut import CUTS, FLASHES, LENGTH, FPS, captions
args = sys.argv[sys.argv.index("--") + 1:]; frames, titles, sound, out = args[:4]
s = bpy.context.scene; r = s.render; f = lambda t: round(t * FPS) + 1
r.fps = FPS; r.resolution_x, r.resolution_y = 1080, 1920; r.resolution_percentage = int(args[4]) if len(args) > 4 else 100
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
for start, end, name, low in [(c[0], c[1], f"c{i:02d}", -370) for i, c in enumerate(captions())] + [(23.3, LENGTH, "logo", 570)]:
    t = q.new_image("t_" + name, os.path.join(titles, name + ".png"), 4 if name == "logo" else 3, f(start), fit_method="ORIGINAL"); t.frame_final_end = f(end); t.blend_type = "ALPHA_OVER"; a = f(start)
    # Напис коротко «підстрибує» навколо власного рядка, а не центра кадру
    beat = ((a, .8), (a + 4, 1.07), (a + 8, 1.0))
    for p in ("scale_x", "scale_y"): key(t.transform, p, *beat)
    key(t.transform, "offset_y", *((at, low * (1 - k)) for at, k in beat))
def cover(name, color, channel, a, b, *points):
    c = q.new_effect(name, "COLOR", channel, frame_start=a, frame_end=b); c.color = color; c.blend_type = "ALPHA_OVER"; key(c, "blend_alpha", *points)
for i, (t, d, a) in enumerate(FLASHES): cover(f"flash{i}", (1, 1, 1), 5, f(t), f(t + d), (f(t), a), (f(t + d) - 1, 0.0))
q.new_sound("sound", sound, 6, 1)
i = r.image_settings; i.file_format = "FFMPEG"; m = r.ffmpeg; m.format = "MPEG4"; m.codec = "H264"; m.constant_rate_factor = "NONE"; m.video_bitrate = 7600; m.maxrate = 11000; m.buffersize = 15000; m.ffmpeg_preset = "GOOD"; m.gopsize = 60
m.audio_codec = "AAC"; m.audio_bitrate = 256; m.audio_mixrate = 48000; m.audio_channels = "STEREO"
r.filepath = out; bpy.ops.render.render(animation=True); print("TRAILER DONE")
