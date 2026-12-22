# Specimen Trail

<img src="docs/icon.png" width="96" alt="">

A small Windows program that follows a specimen from the field, to the DNA tube, to the collection, and tells you what is missing.

- **Specimens:** date, collector, place, coordinates, habitat, method, name, preservation, storage place and a photo. A new specimen copies the site details of the one before.
- **DNA tubes:** which specimen each tube came from, tissue, extraction date, marker, GenBank or BOLD number and the sequence.
- **Check for gaps:** a tube with no specimen, a sequence from an unidentified specimen, a released animal with no photo, swapped or impossible coordinates, dates in the wrong order, repeated tube labels and more.
- **Export:** a [Darwin Core](https://dwc.tdwg.org/terms/) table (the format GBIF uses), a FASTA file of your sequences, and printed labels with a QR code of the specimen ID.

It works without internet and sends nothing anywhere.

## Get it

Download `SpecimenTrail.exe` from the Releases page and run it. There is nothing to install.

The file is not code-signed, so Windows may warn that the publisher is unknown. Choose "More info", then "Run anyway".

### Old computers

Specimen Trail needs .NET Framework 4.

- Windows 8, 8.1, 10 and 11 already have it.
- Windows 7, Vista and XP (with Service Pack 3) may need [.NET Framework 4](https://dotnet.microsoft.com/en-us/download/dotnet-framework) installed first.

It is built against the .NET 4.0 libraries, but it has **not yet been tried on a real Windows 7, Vista or XP computer**. Please tell us if you do.

## Use it

1. **File > New project.** Pick an empty folder and a short prefix such as your initials.
2. **New specimen** in the field or back at the desk. Dates are written as `YYYY-MM-DD`, coordinates as decimal degrees (WGS84).
3. **Add tube** when you take tissue for DNA.
4. Look at **Check for gaps** before you hand anything in.
5. **Export** when you are done.

## Your data

A project is an ordinary folder:

| File | What is in it |
| --- | --- |
| `specimens.csv` | one line per specimen |
| `tubes.csv` | one line per DNA tube |
| `photos/` | the pictures |
| `project.txt` | the ID prefix and the next free number |

Changes are saved by themselves, and the previous version is kept as `.bak`. To back up or share a project, copy the folder. You can open the CSV files in a spreadsheet, but close them there before you go on working in Specimen Trail.

## Build it

On Windows, double-click `build.bat`. It uses the C# compiler that is part of .NET Framework 4, so nothing else is needed. The program appears in `out\`.

`ci.ps1` is what GitHub runs: it builds against the .NET 4.0 libraries and runs the tests in `tests\`.

## Contact us

contact@biomathica.com

## Licence

Apache License 2.0. Made by Biomathica.
