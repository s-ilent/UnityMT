"""Audit retained frame metadata, not original binaries or C# execution."""
import json
from pathlib import Path


def main():
    data = json.loads(Path(__file__).with_name('xfs_values_expected.json').read_text())
    streams = frames = markers = 0
    for group in data.values():
        for name, record in group.items():
            rows = record['frames']
            assert rows and rows[0][2] + rows[0][3] == record['end'], name
            stack = []
            previous = -1
            for index, (ident, typ, offset, size) in enumerate(rows):
                assert ident == index and 0 <= typ < 32768, name
                assert offset > previous and size >= 8, name
                while stack and offset >= stack[-1]:
                    stack.pop()
                if index:
                    assert stack and offset + size <= stack[-1], name
                stack.append(offset + size)
                previous = offset
            for offset, tag in record['markers']:
                assert tag == 0xfffe, name
                assert rows[0][2] <= offset and offset + 4 <= record['end'], name
            streams += 1
            frames += len(rows)
            markers += len(record['markers'])
    assert (streams, frames, markers) == (43, 1716, 127)
    print(f'PASS {streams} retained streams, {frames} sequential frame IDs, {markers} markers')


if __name__ == '__main__':
    main()
