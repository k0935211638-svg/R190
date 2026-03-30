#!/usr/bin/env python3
"""
split_pdf_100.py
----------------
Split one or more PDF files into parts of at most N pages (default 100).

Usage examples:
  # Split a single file (parts saved next to the input by default)
  python split_pdf_100.py --input "/path/to/big.pdf"

  # Split all PDFs inside a folder (non-recursive)
  python split_pdf_100.py --input "/path/to/folder"

  # Custom max pages and custom output directory
  python split_pdf_100.py --input "/path/to/big.pdf" --max-pages 90 --outdir "/path/to/out"

  # Also create a ZIP for each input
  python split_pdf_100.py --input "/path/to/folder" --zip

Notes:
- Requires PyPDF2 or pypdf. Install with:  pip install PyPDF2
- Password-protected PDFs are not supported unless already unlocked.
"""

import os
import sys
import zipfile
import argparse
from typing import List, Dict

# Prefer PyPDF2; fall back to pypdf if unavailable.
try:
    from PyPDF2 import PdfReader, PdfWriter
except Exception:
    try:
        from pypdf import PdfReader, PdfWriter  # type: ignore
    except Exception as e:
        print("ERROR: PyPDF2 or pypdf is required. Install via: pip install PyPDF2", file=sys.stderr)
        sys.exit(1)


def split_pdf_file(input_path: str, outdir: str, max_pages: int = 100) -> Dict:
    """
    Split a single PDF into chunks of <= max_pages. Returns a report dict.
    """
    os.makedirs(outdir, exist_ok=True)
    base = os.path.splitext(os.path.basename(input_path))[0]
    reader = PdfReader(input_path)

    # Basic encrypted check
    if getattr(reader, "is_encrypted", False):
        try:
            reader.decrypt("")  # try empty password
        except Exception:
            raise RuntimeError(f"PDF appears to be encrypted: {input_path}. Provide an unlocked copy.")

    total_pages = len(reader.pages)
    parts: List[Dict] = []
    part_index = 1

    for start in range(0, total_pages, max_pages):
        end = min(start + max_pages, total_pages)
        writer = PdfWriter()
        for page_num in range(start, end):
            writer.add_page(reader.pages[page_num])

        # Out file name with page range
        out_name = f"{base}_part{part_index:02d}_p{start+1:04d}-{end:04d}.pdf"
        out_path = os.path.join(outdir, out_name)
        with open(out_path, "wb") as f:
            writer.write(f)

        parts.append({
            "file": out_path,
            "part": part_index,
            "start_page": start + 1,
            "end_page": end,
            "num_pages": end - start
        })
        part_index += 1

    return {
        "input": input_path,
        "total_pages": total_pages,
        "num_parts": len(parts),
        "parts": parts,
        "outdir": outdir
    }


def zip_parts(parts_info: Dict, to_dir_zip: bool = False) -> str:
    """
    Create a ZIP file for the split parts of a single input.
    If to_dir_zip is True, place zip in the same folder as the parts; otherwise next to the input file.
    Returns the ZIP path.
    """
    if "parts" not in parts_info or not parts_info["parts"]:
        raise ValueError("No parts to zip. Did splitting fail?")

    first_part = parts_info["parts"][0]["file"]
    outdir = parts_info.get("outdir", os.path.dirname(first_part))
    base = os.path.splitext(os.path.basename(parts_info["input"]))[0]
    zip_name = f"{base}_split.zip"
    zip_path = os.path.join(outdir if to_dir_zip else os.path.dirname(parts_info["input"]), zip_name)

    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as z:
        for p in parts_info["parts"]:
            z.write(p["file"], arcname=os.path.basename(p["file"]))
    return zip_path


def collect_inputs(input_path: str) -> List[str]:
    """
    If input_path is a file, return [input_path].
    If it's a directory, return all *.pdf (non-recursive).
    """
    if os.path.isfile(input_path):
        return [input_path]
    if os.path.isdir(input_path):
        items = [os.path.join(input_path, f) for f in os.listdir(input_path) if f.lower().endswith(".pdf")]
        items.sort()
        return items
    raise FileNotFoundError(f"Input not found: {input_path}")


def main():
    parser = argparse.ArgumentParser(description="Split PDF(s) into chunks of <=N pages (default 100).")
    parser.add_argument("--input", required=True, help="Path to a PDF file or a folder containing PDFs.")
    parser.add_argument("--max-pages", type=int, default=100, help="Max pages per part (default: 100).")
    parser.add_argument("--outdir", default=None, help="Output directory (default: alongside each input).")
    parser.add_argument("--zip", action="store_true", help="Also create a ZIP per input containing its parts.")
    parser.add_argument("--zip-to-outdir", action="store_true", help="Put ZIP files in outdir (if set) instead of next to input.")
    args = parser.parse_args()

    inputs = collect_inputs(args.input)
    if not inputs:
        print("No PDF files found.", file=sys.stderr)
        sys.exit(1)

    all_reports = []
    for pdf in inputs:
        # Determine output directory
        if args.outdir:
            pdf_outdir = os.path.join(args.outdir, os.path.splitext(os.path.basename(pdf))[0])
        else:
            pdf_outdir = os.path.join(os.path.dirname(pdf), os.path.splitext(os.path.basename(pdf))[0])

        try:
            report = split_pdf_file(pdf, pdf_outdir, max_pages=args.max_pages)
            all_reports.append(report)
            print(f"[OK] {os.path.basename(pdf)}: {report['num_parts']} part(s), {report['total_pages']} page(s).")
            for p in report["parts"]:
                print(f"   - {os.path.basename(p['file'])}  (pages {p['start_page']}–{p['end_page']})")

            if args.zip:
                zpath = zip_parts(report, to_dir_zip=args.zip_to_outdir or bool(args.outdir))
                print(f"   -> ZIP: {zpath}")
        except Exception as e:
            print(f"[ERR] {pdf}: {e}", file=sys.stderr)

    # Pretty summary at the end
    print("\n=== SUMMARY ===")
    for report in all_reports:
        print(f"{os.path.basename(report['input'])}: {report['num_parts']} part(s), {report['total_pages']} page(s)")
        for p in report["parts"]:
            print(f"  - {os.path.basename(p['file'])} (pages {p['start_page']}–{p['end_page']}, {p['num_pages']} pages)")

if __name__ == "__main__":
    main()
