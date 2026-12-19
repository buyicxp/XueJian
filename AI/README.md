# 雪笺离线识别组件

请将本目录与雪笺.exe 放在一起。程序使用本地 CPU 推理，不需要 Python、账号、云端接口或网络。使用固定英文提示词 `snow on the ground`。推理结束后释放会话，只保留可写区域。

- 模型为 Lüddecke 与 Ecker 的 [CLIPSeg](https://huggingface.co/CIDAS/clipseg-rd64-refined)，原模型卡标注 Apache 2.0，见 [许可证](Apache-2.0.txt)。
- 采用 [Xenova 量化 ONNX 版本](https://huggingface.co/Xenova/clipseg-rd64-refined/tree/924dc94f85f58739f353f94258b33bc47eae4862/onnx) 的 model_quantized.onnx，重命名为 clipseg.onnx，权重未再修改。SHA-256 为 `049010b152839f339d6115e668d560860d0031f7b750b24828c07167ba68812a`。
- [Microsoft ONNX Runtime](https://github.com/microsoft/onnxruntime) 1.32.0 Windows x64，见 [MIT 许可证](ONNXRuntime-LICENSE.txt) 和 [第三方声明](ThirdPartyNotices.txt)。

