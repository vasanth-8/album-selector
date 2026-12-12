# Google Play preparation

Create the app in a Google Play Console account, confirm ownership of the chosen application ID and enroll in Play App Signing. Generate a distributor-signed AAB; an AAB is for store upload and is not a directly installable APK. Protect the upload key and increment versionCode for every uploaded build.

Before submission, verify current target API requirements, developer verification, photo permissions policy, Data safety form, privacy policy URL, content rating, account/store listing, screenshots and internal testing requirements in the Play Console. This development build targets API 36 and requests no broad storage permission. That alone does not establish store compliance.

Complete mobile OAuth, native picker/permission tests, lifecycle/resource tests, accessibility, native sharing, store update behavior and all known mandatory feature gaps first. Use real app screenshots. No Play submission or production signing was performed.
