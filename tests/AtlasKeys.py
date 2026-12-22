# Optional input for tests/QuestQuantities.ps1 -AtlasKeys: writes the native ResearchIconAtlas entry names,
# one per line, read from the local game install. Read-only; keep the output outside the repository.
# Usage: python -I tests/AtlasKeys.py "<game>/FortressCraftPhoenix_Data/data.unity3d" <out.txt>   (needs: pip install UnityPy)
# Raw MonoBehaviour layout (type trees stripped): m_GameObject PPtr(12) m_Enabled(1, align 4)
# m_Script PPtr(12) m_Name(string, align 4) | Texture PPtr(12) | Entries: int32 n, n x (string align4 + Rect 4xf32)
import struct, sys
import UnityPy

src, out = sys.argv[1], sys.argv[2]

def rstr(b, o):
    n = struct.unpack_from('<i', b, o)[0]
    o += 4
    s = b[o:o+n].decode('utf-8', 'replace')
    o += n
    o += (-o) % 4
    return s, o

env = UnityPy.load(src)
found = 0
for obj in env.objects:
    if obj.type.name != 'MonoBehaviour':
        continue
    try:
        raw = obj.get_raw_data()
    except Exception:
        continue
    if len(raw) < 40:
        continue
    try:
        name, o = rstr(raw, 28)
    except Exception:
        continue
    if name != 'ResearchIconAtlas':
        continue
    o += 12
    n = struct.unpack_from('<i', raw, o)[0]
    o += 4
    names = []
    for _ in range(n):
        s, o = rstr(raw, o)
        o += 16
        names.append(s)
    with open(out, 'w', encoding='utf-8') as f:
        f.write('\n'.join(names))
    print('entries', n, 'consumed', o, 'of', len(raw))
    found += 1
print('atlases', found)
