# Third-party notices

## Meta Perception Encoder

The application distributes a modified version of **PE-Core-T16-384** by Meta Platforms, Inc. and affiliates. The bundled model is covered by the [Apache License, Version 2.0](model/LICENSE.PE.txt).

* [Official model and license declaration](https://huggingface.co/facebook/PE-Core-T16-384)
* [Upstream repository](https://github.com/facebookresearch/perception_models)
* [Research paper](https://arxiv.org/abs/2504.13181)
* [Notice included in the executable](model/NOTICE.txt)

Convergence Development converted the model into a fixed-input ONNX graph, quantized selected weights and precomputed text embeddings for its own vocabulary. The original checkpoint and full text encoder are not redistributed. See [model details, checksums and development dependencies](docs/models.md).

## Platform components

The application calls Windows-provided [.NET Framework](https://learn.microsoft.com/en-us/dotnet/framework/), [WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/), [Windows ML](https://learn.microsoft.com/en-us/uwp/api/windows.ai.machinelearning), [OCR](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrengine), [PDF](https://learn.microsoft.com/en-us/uwp/api/windows.data.pdf.pdfdocument) and [Shell recycling](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itransfersource-recycleitem) interfaces. These components come from the Windows installation.

Third-party names in screen recognition rules identify apps, games or services that may be visible in a screenshot. They remain the property of their respective owners. No affiliation or endorsement is implied.
