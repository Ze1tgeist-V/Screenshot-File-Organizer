# Recognition models and sources

[Home](../README.md) · [User guide](guide.md) · [Build instructions](windows.md)

## What the executable contains

| Component | Role | Source |
| --- | --- | --- |
| Meta PE-Core-T16-384 | Scores 225 predefined visual choices, including an unknown class, on a 384 × 384 input. | [Official checkpoint](https://huggingface.co/facebook/PE-Core-T16-384/blob/main/PE-Core-T16-384.pt) · [Model card](https://huggingface.co/facebook/PE-Core-T16-384) · [Meta source repository](https://github.com/facebookresearch/perception_models) |
| Windows ML | Runs the embedded ONNX graph on the CPU. | [Windows ML API](https://learn.microsoft.com/en-us/uwp/api/windows.ai.machinelearning) · [Inference code](../Perception.cs) |
| Windows OCR | Reads visible text. Screen headings, active apps and recognizable titles can narrow a label. | [OcrEngine](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrengine) · [Reader](../Naming.cs) · [Title rules](../Details.cs) |
| Layout classifier | Recognizes broad patterns such as charts, galleries and spreadsheets using a random forest trained on procedural thumbnails. | [Training script](../training/train.py) · [Runtime](../Vision.cs) · [Forest](../labels.bin) |
| Document reader | Renders PDF first pages for OCR. Reads bounded DOCX XML and plain text, then checks headings, dates and English terms. | [Windows PDF API](https://learn.microsoft.com/en-us/uwp/api/windows.data.pdf.pdfdocument) · [Document rules](../Documents.cs) |

## Adapting the Meta model

The source model is described in Daniel Bolya et al., [Perception Encoder: The best visual embeddings are not at the output of the network](https://arxiv.org/abs/2504.13181). Meta distributes the referenced model under [Apache License 2.0](../model/LICENSE.PE.txt). See the [modification notice](../model/NOTICE.txt).

The [exporter](../model/export.py) verifies the checkpoint hash, computes text embeddings from [label prompts](../model/prompts.txt) and [cached token IDs](../model/tokens.json), then writes a fixed-size [ONNX](https://onnx.ai/) graph with quantized weights. The app ships the visual scoring graph and precomputed class vectors. The original text encoder and the full checkpoint stay out of the executable. The graph output name occupies the first line of [classes.txt](../model/classes.txt). Subsequent lines identify scores in order.

The model cannot write free-form captions. Similar looking screens can receive the same label. A blurry title, unusual language or tiny toolbar can produce an incorrect name. **Categories only** avoids copying screen titles. **Remember label corrections** uses saved labels and screen fingerprints without retraining the model. Manual corrections can still be wrong for a similar screen.

**Find duplicates** uses SHA-256 for content comparisons. The separate similarity check compares aspect ratio, a small color sample, a perceptual hash and local contrast. It can miss variants or group distinct images. [Comparison code](../LibraryScan.cs)

## Verify and reproduce the bundled data

| File | SHA-256 |
| --- | --- |
| Original Meta checkpoint, obtained separately | `868f89f066b7c1ae51add02d2cb7b925fd051076282773f2ec3c71359fbdaf3b` |
| [model/pe.onnx](../model/pe.onnx) | `e50f07f13dd5a882467f081d8dad51639b3cb84f5f1a8a1c592eb1a7381a8a81` |
| [labels.bin](../labels.bin) | `ecd89a11043954b528b1db7192bd4d1c3cb79c272c5fb7dbec29d9219d90a2a2` |

A normal build uses the included binaries. To regenerate the graph, use Python 3.12, [PyTorch](https://pytorch.org/) 2.8 and [NumPy](https://numpy.org/) 1.26. Download the original checkpoint from the link above. From the repository root run

```powershell
python model/export.py "PATH_TO_PE-Core-T16-384.pt"
```

If prompts change, install [Transformers](https://github.com/huggingface/transformers) and pass a local [CLIP tokenizer](https://huggingface.co/openai/clip-vit-base-patch32/tree/main) directory containing vocab.json and merges.txt as the second argument. The separate layout model uses NumPy, [OpenCV](https://opencv.org/) and [scikit-learn](https://scikit-learn.org/) 1.7.2. Its generator is `python training/train.py`.

Generated weights may differ across tool versions. Validate any replacement on non-sensitive samples, review the vocabulary and update the hashes in [build.ps1](../build.ps1) and this table together. No training dependencies are required to run the app.
