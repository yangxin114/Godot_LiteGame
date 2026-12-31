"""Read-only grid and alpha checks for Tianxi PNG exports."""
import argparse
import sys
from PIL import Image


def positive(value):
    number = int(value)
    if number <= 0:
        raise argparse.ArgumentTypeError("expected positive integer")
    return number


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("file")
    parser.add_argument("width", type=positive)
    parser.add_argument("height", type=positive)
    parser.add_argument("--grid", type=positive, nargs=2, default=(1, 1),
                        metavar=("COLUMNS", "ROWS"))
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--alpha", action="store_true", help="require transparent space in each cell")
    mode.add_argument("--opaque", action="store_true", help="require solid coverage")
    args = parser.parse_args()
    w, h = args.width, args.height
    cols, rows = args.grid
    expected = (w * cols, h * rows)
    with Image.open(args.file) as src:
        if src.format != "PNG" or src.size != expected or src.is_animated:
            print(f"Expected static PNG {expected}, got {src.format} {src.size}, animated={src.is_animated}")
            return 1
        alpha = src.convert("RGBA").getchannel("A")
    failed = False
    for row in range(rows):
        for col in range(cols):
            x, y = col * w, row * h
            cell = alpha.crop((x, y, x + w, y + h))
            low, high = cell.getextrema()
            box = cell.getbbox()
            if not high:
                result = "empty"
            elif args.alpha and low != 0:
                result = "missing transparent background"
            elif args.opaque and low != 255:
                result = "unexpected transparency"
            else:
                result = "ok"
            failed |= result != "ok"
            semi = sum(cell.histogram()[1:255])
            print(f"cell[{col},{row}] {result}, bbox={box}, partial_alpha={semi}")
    return int(failed)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except OSError as error:
        sys.exit(str(error))
