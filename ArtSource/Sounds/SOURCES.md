# Звідки звуки

Самих записів у репозиторії немає, лише готові вирізані звуки в `Assets/Audio`. Усі джерела можна вільно
використовувати в іграх, зокрема комерційних, і згадувати авторів не вимагається.

| Джерело | Ліцензія | Що взято |
|---|---|---|
| [BigSoundBank](https://bigsoundbank.com) (Joseph Sardin) | CC0 1.0 | Більшість голосів, крила, копита, удари, помахи, вода, земля. `bsb0546` - це файл `https://bigsoundbank.com/UPLOAD/ogg/0546.ogg` |
| [Yellowstone Sound Library](https://www.nps.gov/yell/learn/photosmultimedia/soundlibrary.htm) (NPS) | суспільне надбання | `goose_4` гусак, `fox_9` лис, `bison_*` бізон для бика |
| [Rocky Mountain Sound Library](https://www.nps.gov/romo/learn/photosmultimedia/soundlibrary.htm) (NPS) | суспільне надбання | `turkey_*` індик |
| [NPS Sound Gallery](https://www.nps.gov/subjects/sound/gallery.htm) | суспільне надбання | `ram_8` барани б'ються рогами |
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | CC0 1.0 | Постріли й механіка зброї |

Як зібрати знову:

1. Завантажити записи в одну теку під іменами з таблиці.
2. `blender --background --python decode.py -- <записи> <тека npy>`
3. `python build_farm.py <тека npy>` для тварин і здібностей, `python build_guns.py <тека npy>` для зброї.
