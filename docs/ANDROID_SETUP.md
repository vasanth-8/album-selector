# Android setup

Use the existing .NET SDK 10.0.405 and JDK 21. Android Studio is optional. In PowerShell, inspect tools first:

```powershell
dotnet --info
dotnet workload list
Get-Command java,javac,adb -ErrorAction SilentlyContinue
```

Install the Android workload only if missing: `dotnet workload install android`. Run `./setup_android.ps1 -JavaSdkDirectory 'C:\path\to\jdk-21'`. Without ANDROID_HOME the SDK is installed under `artifacts/android-sdk`; JavaSdkDirectory points at the JDK root, not bin. Setup accepts Android SDK licences through the documented dependency-install target.

```powershell
./download_models.ps1
./build_android.ps1 -Configuration Release -Architecture arm64
./build_android.ps1 -Configuration Release -Architecture universal
./run_android.ps1 -Architecture x64
```

Architectures are arm64, x64, or universal (ARM64 + x64). Builds disable DirectML and use the CPU ONNX package. Default release APK signing uses the Android development key; the filename explicitly says debug-signed. The unsigned AAB requires distributor signing before store submission. See ANDROID_SIGNING_GUIDE.md.

For an emulator, use SDK Manager to install `emulator` and `system-images;android-36;default;x86_64`, create an AVD with avdmanager, then start it and run `adb devices -l`. Physical-device testing needs USB debugging and explicit authorization on the device. No all-files permission is requested. Imports use system picker streams and app-private byte copies; arbitrary folder grants and MediaStore collections are not yet implemented.
