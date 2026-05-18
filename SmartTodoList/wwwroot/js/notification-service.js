/* ===================================================
   SMART TODO LIST - NotificationService Module (ES Module)
   =================================================== */

import ToastService from './toast-service.js';

class NotificationServiceClass {
    constructor() {
        this.userId = null;
        this.dismissedKey = null;
        
        // Runtime Session Spam prevention (tracks items actively shown in current tab session)
        this.activeAlertKeys = new Set();
        
        // Tracks active setTimeout IDs scoped by alert keys
        this.activeTimers = new Map();

        // Polling loop controls
        this.BASE_INTERVAL = 5000; // 5 seconds
        this.currentInterval = this.BASE_INTERVAL;
        this.timerId = null;

        // Visibility handles
        this.visibilityListener = null;

        // Teardown checker
        this.isDestroyed = false;
    }

    /**
     * Start the notification watcher scoped under current user context.
     * @param {string} userId - Authenticated user GUID
     */
    start(userId) {
        if (!userId) {
            console.error("[NotificationService] Start called without user ID.");
            return;
        }

        this.userId = userId;
        this.dismissedKey = `smarttodo.alert.dismissed.${this.userId}`;
        this.isDestroyed = false;

        // 1. Ask for browser OS desktop notification permissions safely
        this._requestNotificationPermission();

        // 2. Perform initial TTL cleaning of stale dismissed items (older than 24h)
        this._cleanExpiredDismissals();

        // 3. Kick off immediate query
        this.checkDeadlines();

        // 4. Setup background visibility listener to pause unnecessary API requests
        this._setupVisibilityChangeWatcher();
    }

    /**
     * Force check backend alerts.
     */
    async checkDeadlines() {
        if (this.isDestroyed || !this.userId || (document.visibilityState && document.visibilityState === 'hidden')) {
            return;
        }

        try {
            const response = await fetch('/api/alerts/upcoming');
            
            if (!response.ok) {
                throw new Error(`Server returned status code: ${response.status}`);
            }

            const alerts = await response.json();

            // Reset polling backoff upon successful recovery
            this._resetInterval();

            alerts.forEach(alert => {
                this.scheduleAlert(alert);
            });

            // Re-schedule normal polling
            this._scheduleNextCheck();
        } catch (err) {
            console.warn("[NotificationService] Failed to query upcoming deadlines:", err);
            // Apply exponential backoff so we do not hammer a failing IIS instance
            this._increaseIntervalBackoff();
            this._scheduleNextCheck();
        }
    }

    /**
     * Schedule an alert for a specific due date.
     * If already overdue or due now, triggers immediately.
     */
    scheduleAlert(alert) {
        const dedupKey = `${alert.type}_${alert.id}_${alert.triggerAtUtc}`;
        const dismissedList = this._getDismissedList();

        // Deduplicate against active keys or already dismissed list
        if (this.activeAlertKeys.has(dedupKey) || dismissedList.some(d => d.key === dedupKey)) {
            return;
        }

        this.activeAlertKeys.add(dedupKey);

        const targetTime = new Date(alert.triggerAtUtc);
        const now = new Date();
        const delayMs = targetTime.getTime() - now.getTime();

        if (delayMs <= 0) {
            // Trigger overdue/due immediately
            this.triggerAlert(alert, dedupKey);
        } else {
            console.log(`[NotificationService] Scheduled alert for "${alert.title}" in ${delayMs}ms.`);
            const timeoutId = setTimeout(async () => {
                this.activeTimers.delete(dedupKey);
                // Perform lightweight single-item revalidation before presenting to user
                const isValid = await this.revalidateAlert(alert);
                if (isValid) {
                    this.triggerAlert(alert, dedupKey);
                } else {
                    console.log(`[NotificationService] Scheduled alert for "${alert.title}" invalidated (completed or rescheduled). Skipping.`);
                }
            }, delayMs);

            this.activeTimers.set(dedupKey, timeoutId);
        }
    }

    /**
     * Revalidate the task status with the database before showing a toast
     */
    async revalidateAlert(alert) {
        if (alert.type !== 'task') {
            return true;
        }
        try {
            const response = await fetch(`/api/alerts/check/${alert.id}`);
            if (!response.ok) {
                return false; // Task deleted or not accessible
            }
            const data = await response.json();
            if (data.isCompleted) {
                return false; // Already completed
            }
            // Check if the due date has changed significantly (tolerance of 2 seconds)
            if (alert.triggerAtUtc && data.dueDateUtc) {
                const originalTime = new Date(alert.triggerAtUtc).getTime();
                const freshTime = new Date(data.dueDateUtc).getTime();
                if (Math.abs(originalTime - freshTime) > 2000) {
                    return false; // Rescheduled
                }
            }
            return true;
        } catch (err) {
            console.warn("[NotificationService] Revalidation check failed, skipping toast for safety:", err);
            return false;
        }
    }

    /**
     * Triggers the custom visual elements of the alert
     */
    triggerAlert(alert, dedupKey) {
        // Prevent double triggers across concurrent page sessions/tabs checking storage
        const dismissedList = this._getDismissedList();
        if (dismissedList.some(d => d.key === dedupKey)) {
            return;
        }

        let toastType = 'info';
        let header = 'Upcoming Event';
        let bodyText = `"${alert.title}" starts soon.`;

        if (alert.type === 'task') {
            const targetTime = new Date(alert.triggerAtUtc);
            const now = new Date();
            const isOverdue = targetTime <= now;

            if (isOverdue) {
                toastType = 'error';
                header = 'Task Overdue!';
                bodyText = `"${alert.title}" is overdue.`;
            } else {
                toastType = 'warning';
                header = 'Task Due Now';
                bodyText = `"${alert.title}" is due now.`;
            }
        }

        // Trigger visual custom glassmorphic toasts
        ToastService.showToast(header, bodyText, toastType, 7000);

        // Fire browser notification
        this._triggerDesktopNotification(header, bodyText, dedupKey);
    }

    /**
     * Clear all listeners, intervals, and channels safely.
     */
    destroy() {
        this.isDestroyed = true;
        this.activeAlertKeys.clear();
        
        // Clean up all scheduled timeouts
        for (const [key, timeoutId] of this.activeTimers.entries()) {
            clearTimeout(timeoutId);
        }
        this.activeTimers.clear();

        if (this.timerId) {
            clearTimeout(this.timerId);
            this.timerId = null;
        }
        if (this.visibilityListener) {
            document.removeEventListener('visibilitychange', this.visibilityListener);
            this.visibilityListener = null;
        }
    }

    /* --- PRIVATE HELPERS --- */

    _requestNotificationPermission() {
        if ('Notification' in window && Notification.permission === 'default') {
            try {
                Notification.requestPermission();
            } catch (e) {
                // ignore
            }
        }
    }

    _getDismissedList() {
        if (!this.dismissedKey) return [];
        try {
            const raw = localStorage.getItem(this.dismissedKey);
            return raw ? JSON.parse(raw) : [];
        } catch (e) {
            return [];
        }
    }

    _saveDismissal(key) {
        if (!this.dismissedKey) return;
        try {
            const list = this._getDismissedList();
            if (!list.some(d => d.key === key)) {
                list.push({
                    key: key,
                    timestamp: new Date().toISOString()
                });
                localStorage.setItem(this.dismissedKey, JSON.stringify(list));
            }
        } catch (e) {
            console.error("[NotificationService] Failed to write alert dismissal to local storage:", e);
        }
    }

    _cleanExpiredDismissals() {
        if (!this.dismissedKey) return;
        try {
            const list = this._getDismissedList();
            const now = new Date();
            const oneDayMs = 24 * 60 * 60 * 1000;

            const filtered = list.filter(item => {
                const ageMs = now - new Date(item.timestamp);
                return ageMs < oneDayMs; // Expire after 24h (TTL)
            });

            if (filtered.length !== list.length) {
                localStorage.setItem(this.dismissedKey, JSON.stringify(filtered));
                console.log(`[NotificationService] Pruned ${list.length - filtered.length} stale alert dismissals.`);
            }
        } catch (e) {
            // ignore
        }
    }

    _triggerDesktopNotification(title, body, dedupKey) {
        if ('Notification' in window && Notification.permission === 'granted') {
            try {
                const options = {
                    body: body,
                    icon: '/favicon.ico',
                    tag: dedupKey
                };
                const n = new Notification(title, options);

                // Professional click handling focuses the user's window context
                n.onclick = (e) => {
                    e.preventDefault();
                    window.focus();
                    n.close();
                };

                // Save dismissal upon spawn or click to prevent repeating notices
                this._saveDismissal(dedupKey);
            } catch (e) {
                // fallback gracefully
            }
        } else {
            // If browser notification not active/granted, dismiss it to avoid repeating toasts
            this._saveDismissal(dedupKey);
        }
    }

    _setupVisibilityChangeWatcher() {
        this.visibilityListener = () => {
            if (document.visibilityState === 'hidden') {
                // Pause background operations entirely
                if (this.timerId) {
                    clearTimeout(this.timerId);
                    this.timerId = null;
                }
            } else if (document.visibilityState === 'visible') {
                // Resume and query immediately
                this.checkDeadlines();
            }
        };
        document.addEventListener('visibilitychange', this.visibilityListener);
    }

    _scheduleNextCheck() {
        if (this.timerId) {
            clearTimeout(this.timerId);
        }
        if (this.isDestroyed) return;
        this.timerId = setTimeout(() => this.checkDeadlines(), this.currentInterval);
    }

    _increaseIntervalBackoff() {
        // Backoff scale: 5s -> 15s -> 30s -> 60s max
        if (this.currentInterval === this.BASE_INTERVAL) {
            this.currentInterval = 15000;
        } else if (this.currentInterval === 15000) {
            this.currentInterval = 30000;
        } else {
            this.currentInterval = 60000;
        }
        console.log(`[NotificationService] API request failed; increased backoff interval to ${this.currentInterval / 1000}s`);
    }

    _resetInterval() {
        this.currentInterval = this.BASE_INTERVAL;
    }
}

const NotificationService = new NotificationServiceClass();
export default NotificationService;
