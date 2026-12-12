# Android signing

Default APKs are signed with the .NET Android development key and named `debug-signed`, including Release-compiled development APKs. They are for testing, not production identity. The AAB is copied unsigned when no distribution key is configured. Verify APK identity with `apksigner verify --verbose --print-certs FILE.apk`; inspect the certificate, not only successful verification.

Create and securely back up a distributor keystore outside the repository. Set ANDROID_KEYSTORE_PATH, ANDROID_KEYSTORE_PASSWORD, ANDROID_KEY_ALIAS and ANDROID_KEY_PASSWORD in the process environment, then run:

```powershell
./build_android.ps1 -Configuration Release -Architecture arm64 -Signed
./build_android.ps1 -Configuration Release -Architecture universal -Signed
```

The script uses restricted temporary password files for APK/AAB compatibility, removes them after publishing, and never prints passwords. Protect the keystore and avoid diagnostic build logging that could reveal secrets. Verify signed APKs with apksigner and AAB signatures with `jarsigner -verify -verbose -certs FILE.aab`. Preserve the same signing identity for direct APK upgrades; changing it usually requires uninstalling and loses private app data.

For CI, store an encoded keystore and passwords in protected environment secrets, decode only to runner temporary storage, set ANDROID_KEYSTORE_PATH, call the same -Signed script and delete the keystore in an always cleanup step. Names: ANDROID_KEYSTORE_BASE64, ANDROID_KEYSTORE_PASSWORD, ANDROID_KEY_ALIAS, ANDROID_KEY_PASSWORD. The current default workflow intentionally produces development artifacts and does not consume these credentials automatically.
