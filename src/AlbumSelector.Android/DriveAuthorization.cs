using Android.App;
using Android.Content;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using Android.Gms.Tasks;
using Android.Runtime;

namespace AlbumSelector.Android;

internal sealed class DriveAuthorization(Activity activity)
{
    private int requestSequence;
    private int activeRequestCode;
    private readonly SemaphoreSlim gate = new(1, 1);
    private TaskCompletionSource<string>? pending;
    public async System.Threading.Tasks.Task<string> AuthorizeAsync(System.Threading.CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending = completion; activeRequestCode = 4911 + requestSequence++ % 1000;
            var request = AuthorizationRequest.InvokeBuilder()!.SetRequestedScopes(new[] { new Scope("https://www.googleapis.com/auth/drive.readonly") })!.Build()!;
            Identity.GetAuthorizationClient(activity)!.Authorize(request)!.AddOnCompleteListener(activity, new Completion(task =>
            {
                if (!ReferenceEquals(pending, completion)) return;
                if (!task.IsSuccessful) { pending?.TrySetException(new InvalidOperationException("Google Drive authorization failed. Register this Android package and signing certificate in Google Cloud, and allow this account in the consent screen. " + task.Exception?.Message)); return; }
                try { Complete(task.Result!.JavaCast<AuthorizationResult>()!); } catch (Exception e) { pending?.TrySetException(e); }
            }));
            return await completion.Task.WaitAsync(TimeSpan.FromMinutes(3), ct);
        }
        finally { pending = null; gate.Release(); }
    }
    private void Complete(AuthorizationResult result)
    {
        if (result.HasResolution)
            activity.StartIntentSenderForResult(result.PendingIntent!.IntentSender, activeRequestCode, null, 0, 0, 0);
        else if (!string.IsNullOrWhiteSpace(result.AccessToken)) pending?.TrySetResult(result.AccessToken);
        else pending?.TrySetException(new InvalidOperationException("Google did not grant read access to Drive."));
    }
    public void HandleResult(int requestCode, Result resultCode, Intent? data)
    {
        if (pending is null || requestCode != activeRequestCode) return;
        if (resultCode != Result.Ok || data is null) { pending.TrySetCanceled(); return; }
        try { Complete(Identity.GetAuthorizationClient(activity)!.GetAuthorizationResultFromIntent(data)!); }
        catch (Exception e) { pending.TrySetException(new InvalidOperationException("Google Drive sign-in could not complete.", e)); }
    }
    private sealed class Completion(Action<global::Android.Gms.Tasks.Task> action) : Java.Lang.Object, IOnCompleteListener
    { public void OnComplete(global::Android.Gms.Tasks.Task task) => action(task); }
}
