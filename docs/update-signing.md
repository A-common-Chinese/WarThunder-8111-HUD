# 更新 manifest 签名

更新器只信任由本项目私钥签名的 `update-manifest.json`。

## 密钥位置

```text
私钥（绝不提交）：
  ..\wt-hud-secrets\update-signing-private.pem

公钥（提交）：
  assets\update\update-public.pem
```

`assets\update\update-public.pem` 会被嵌入更新检查器。

## 生成密钥

只能执行一次；如果已有密钥，不要重新生成，否则旧客户端会拒绝新 manifest。

```powershell
scripts\generate-update-key.ps1
```

需要换密钥时使用 `-Force`，但这会破坏现有客户端信任链，必须先在程序里内置新公钥。

## 签名

```powershell
scripts\sign-update.ps1 -Manifest path\to\update-manifest.json -Verify
```

生成：

```text
update-manifest.json
update-manifest.json.sig
```

签名格式：

```text
ECDSA P-256 / SHA-256
IeeeP1363FixedFieldConcatenation（原始 64 字节 r||s）
```

不要用 OpenSSL `dgst` 的 DER 输出，除非程序按 DER 验证。

## 发布

上传到同一个 GitHub Release：

```text
WtHud-x.y.z-setup.exe
update-manifest.json
update-manifest.json.sig
```

`update-manifest.json` 里的 installer SHA-256 必须等于实际上传的 setup。

## 验证

```powershell
dotnet run --project tools\UpdateSigner\UpdateSigner.csproj -- `
  verify update-manifest.json update-manifest.json.sig assets\update\update-public.pem
```

## 备份

私钥至少保留两份离线备份。  
私钥丢失意味着现有客户端无法验证后续更新，只能发布一个内置新公钥的手动安装版本。
