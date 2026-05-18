/* ===================================================
   SMART TODO LIST - ToastService Module (ES Module)
   =================================================== */

class ToastServiceClass {
    constructor() {
        this.MAX_ACTIVE_TOASTS = 3;
        this.activeToasts = [];
        this.toastQueue = [];
        this.container = null;
        
        // Advanced User-Interaction Web Audio API Autoplay Unlocker
        this.audioCtx = null;
        this.mutedChimePending = false;
        this._setupAudioUnlocker();
    }

    _setupAudioUnlocker() {
        const unlock = () => {
            this._ensureAudioContext();
            if (this.audioCtx && this.audioCtx.state === 'suspended') {
                this.audioCtx.resume().then(() => {
                    console.log("[ToastService] Web Audio API context resumed successfully via user interaction.");
                    if (this.mutedChimePending) {
                        this._playChime();
                        this.mutedChimePending = false;
                    }
                    this._removeUnlockListeners(unlock);
                });
            } else if (this.audioCtx && this.audioCtx.state === 'running') {
                if (this.mutedChimePending) {
                    this._playChime();
                    this.mutedChimePending = false;
                }
                this._removeUnlockListeners(unlock);
            }
        };

        document.addEventListener('click', unlock, { capture: true, passive: true });
        document.addEventListener('keydown', unlock, { capture: true, passive: true });
        document.addEventListener('touchstart', unlock, { capture: true, passive: true });
        document.addEventListener('mousedown', unlock, { capture: true, passive: true });
    }

    _removeUnlockListeners(listener) {
        document.removeEventListener('click', listener, { capture: true });
        document.removeEventListener('keydown', listener, { capture: true });
        document.removeEventListener('touchstart', listener, { capture: true });
        document.removeEventListener('mousedown', listener, { capture: true });
    }

    _ensureAudioContext() {
        if (!this.audioCtx) {
            const AudioContextClass = window.AudioContext || window.webkitAudioContext;
            if (AudioContextClass) {
                this.audioCtx = new AudioContextClass();
            }
        }
    }

    /**
     * Triggers a glassmorphic toast notification.
     * @param {string} title - Heading text
     * @param {string} message - Descriptive body text
     * @param {string} type - 'info' | 'success' | 'warning' | 'error'
     * @param {number} duration - Autohide delay in ms (default 5000)
     */
    showToast(title, message, type = 'info', duration = 5000) {
        const toastRequest = { title, message, type, duration };

        if (this.activeToasts.length >= this.MAX_ACTIVE_TOASTS) {
            this.toastQueue.push(toastRequest);
            return;
        }

        // Play premium notification chime sound
        this._playChime();

        this._renderToast(toastRequest);
    }

    /**
     * Synthesizes a high-fidelity, premium glassmorphic chime notification sound.
     */
    _playChime() {
        try {
            this._ensureAudioContext();
            if (!this.audioCtx) return;

            if (this.audioCtx.state === 'suspended') {
                this.mutedChimePending = true;
                // Attempt programmatic resume
                this.audioCtx.resume();
                return;
            }

            const now = this.audioCtx.currentTime;
            
            // Primary High-frequency crystal oscillator (Sine wave)
            const osc1 = this.audioCtx.createOscillator();
            const gain1 = this.audioCtx.createGain();
            osc1.type = 'sine';
            osc1.frequency.setValueAtTime(880, now); // A5 note
            osc1.frequency.exponentialRampToValueAtTime(1320, now + 0.12); // Ramp to E6
            gain1.gain.setValueAtTime(0.12, now);
            gain1.gain.exponentialRampToValueAtTime(0.001, now + 0.5);
            osc1.connect(gain1);
            gain1.connect(this.audioCtx.destination);
            
            // Supporting warm mid-frequency resonance oscillator
            const osc2 = this.audioCtx.createOscillator();
            const gain2 = this.audioCtx.createGain();
            osc2.type = 'sine';
            osc2.frequency.setValueAtTime(440, now); // A4 note
            osc2.frequency.exponentialRampToValueAtTime(660, now + 0.15); // Ramp to E5
            gain2.gain.setValueAtTime(0.08, now);
            gain2.gain.exponentialRampToValueAtTime(0.001, now + 0.7);
            osc2.connect(gain2);
            gain2.connect(this.audioCtx.destination);
            
            osc1.start(now);
            osc2.start(now);
            osc1.stop(now + 0.7);
            osc2.stop(now + 0.7);
        } catch (e) {
            console.warn("[ToastService] Web Audio API chime error:", e);
        }
    }

    /**
     * Clean teardown of all active toasts, queues, and container element.
     */
    destroy() {
        this.toastQueue = [];
        // Force dismantle all active toasts
        [...this.activeToasts].forEach(toastData => {
            this._removeToast(toastData.element, true);
        });
        if (this.container) {
            try {
                this.container.remove();
            } catch (e) {}
            this.container = null;
        }
    }

    /* --- PRIVATE HELPERS --- */

    _getOrCreateContainer() {
        if (!this.container) {
            this.container = document.getElementById('toast-container');
            if (!this.container) {
                this.container = document.createElement('div');
                this.container.id = 'toast-container';
                this.container.className = 'toast-container';
                document.body.appendChild(this.container);
            }
        }
        return this.container;
    }

    _renderToast(toastData) {
        const container = this._getOrCreateContainer();
        const toast = document.createElement('div');
        toast.className = `custom-toast ${toastData.type}`;
        
        let icon = 'info';
        if (toastData.type === 'success') icon = 'check_circle';
        if (toastData.type === 'warning') icon = 'warning';
        if (toastData.type === 'error') icon = 'error';

        toast.innerHTML = `
            <div class="toast-icon">
                <span class="material-symbols-rounded">${icon}</span>
            </div>
            <div class="custom-toast-content">
                <div class="custom-toast-title"></div>
                <div class="custom-toast-message"></div>
            </div>
            <button class="custom-toast-close" aria-label="Close Notification">
                <span class="material-symbols-rounded" style="font-size: 14px;">close</span>
            </button>
        `;

        // Render strings as textContent to absolutely eliminate XSS
        toast.querySelector('.custom-toast-title').textContent = toastData.title;
        toast.querySelector('.custom-toast-message').textContent = toastData.message;

        container.appendChild(toast);

        // Timer controller
        const toastState = {
            element: toast,
            duration: toastData.duration,
            timeRemaining: toastData.duration,
            timerId: null,
            startTime: null
        };

        this.activeToasts.push(toastState);

        // Click Handler for manual close button
        const closeBtn = toast.querySelector('.custom-toast-close');
        const handleCloseClick = () => {
            this._removeToast(toast);
        };
        closeBtn.addEventListener('click', handleCloseClick);
        toastState.closeBtnListener = handleCloseClick;

        // Auto-dismiss Timer controller logic
        const startTimer = () => {
            toastState.startTime = Date.now();
            toastState.timerId = setTimeout(() => {
                this._removeToast(toast);
            }, toastState.timeRemaining);
        };

        const pauseTimer = () => {
            clearTimeout(toastState.timerId);
            toastState.timeRemaining -= (Date.now() - toastState.startTime);
            if (toastState.timeRemaining < 100) {
                toastState.timeRemaining = 100; // Keep a tiny buffer
            }
        };

        startTimer();

        // Mouse Hover Listeners (Pause / Resume logic)
        const handleMouseEnter = () => {
            pauseTimer();
        };
        const handleMouseLeave = () => {
            startTimer();
        };

        toast.addEventListener('mouseenter', handleMouseEnter);
        toast.addEventListener('mouseleave', handleMouseLeave);
        toastState.mouseEnterListener = handleMouseEnter;
        toastState.mouseLeaveListener = handleMouseLeave;
    }

    _removeToast(toastElement, immediate = false) {
        const index = this.activeToasts.findIndex(t => t.element === toastElement);
        if (index === -1) return;

        const toastState = this.activeToasts[index];
        this.activeToasts.splice(index, 1);

        // Clear timers and event listeners for perfect garbage collection
        clearTimeout(toastState.timerId);
        
        try {
            const closeBtn = toastElement.querySelector('.custom-toast-close');
            if (closeBtn && toastState.closeBtnListener) {
                closeBtn.removeEventListener('click', toastState.closeBtnListener);
            }
            if (toastState.mouseEnterListener) {
                toastElement.removeEventListener('mouseenter', toastState.mouseEnterListener);
            }
            if (toastState.mouseLeaveListener) {
                toastElement.removeEventListener('mouseleave', toastState.mouseLeaveListener);
            }
        } catch (e) {
            // ignore
        }

        const finalizeRemoval = () => {
            try {
                toastElement.remove();
            } catch (e) {}
            
            // Render next queued items
            if (this.toastQueue.length > 0 && this.activeToasts.length < this.MAX_ACTIVE_TOASTS) {
                const nextItem = this.toastQueue.shift();
                this._renderToast(nextItem);
            }
        };

        if (immediate) {
            finalizeRemoval();
        } else {
            toastElement.classList.add('hide');
            // Wait for sliding CSS animations to complete
            setTimeout(finalizeRemoval, 300);
        }
    }
}

const ToastService = new ToastServiceClass();
if (typeof window !== 'undefined') {
    window.ToastService = ToastService;
}
export default ToastService;
