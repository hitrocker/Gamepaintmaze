package com.hitrocker.paintmaze.review;

import android.app.Activity;

import com.google.android.play.core.review.ReviewInfo;
import com.google.android.play.core.review.ReviewManager;
import com.google.android.play.core.review.ReviewManagerFactory;
import com.unity3d.player.UnityPlayer;

/**
 * Starts the Google Play in-app review flow. Play decides whether the card is
 * actually shown (quota, already reviewed, sideloaded build), so the result
 * only says the flow finished, never whether the player left a review.
 */
public final class PlayReviewBridge {
    private PlayReviewBridge() {
    }

    public static void requestReview(String gameObject, String doneMethod) {
        Activity activity = UnityPlayer.currentActivity;
        if (activity == null) {
            send(gameObject, doneMethod, "unavailable");
            return;
        }

        ReviewManager manager = ReviewManagerFactory.create(activity);
        manager.requestReviewFlow().addOnCompleteListener(request -> {
            if (!request.isSuccessful()) {
                send(gameObject, doneMethod, "request_failed");
                return;
            }

            ReviewInfo info = request.getResult();
            manager.launchReviewFlow(activity, info)
                    .addOnCompleteListener(launch -> send(gameObject, doneMethod, "completed"));
        });
    }

    private static void send(String gameObject, String method, String message) {
        if (gameObject == null || gameObject.isEmpty() || method == null || method.isEmpty()) {
            return;
        }
        UnityPlayer.UnitySendMessage(gameObject, method, message);
    }
}
