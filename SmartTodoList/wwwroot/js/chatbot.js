/* ===================================================
   SMART TODO LIST - Chatbot Module (ES Module)
   Premium Voice Assistant Enabled
   =================================================== */

import ChatStore from './chat-store.js';

document.addEventListener('DOMContentLoaded', () => {
    const chatFab = document.getElementById('chat-fab');
    const chatPanel = document.getElementById('chat-panel');
    const chatInput = document.getElementById('chat-input');
    const chatSendBtn = document.getElementById('chat-send-btn');
    const chatMessages = document.getElementById('chat-messages');

    // Action Header Buttons
    const chatClearBtn = document.getElementById('chat-clear-btn');
    const chatCloseBtn = document.getElementById('chat-close-btn');

    // Confirm Overlay Elements
    const confirmOverlay = document.getElementById('chat-confirm-overlay');
    const confirmCancelBtn = document.getElementById('chat-confirm-cancel');
    const confirmYesBtn = document.getElementById('chat-confirm-yes');

    // Voice Elements
    const chatMicBtn = document.getElementById('chat-mic-btn');
    const chatMicWave = document.getElementById('chat-mic-wave');
    const chatVoiceToggle = document.getElementById('chat-voice-toggle');

    if (!chatPanel) return;

    // Grab User ID from Layout Data-Attribute
    const userId = chatPanel.dataset.userId;
    if (!userId) {
        console.warn("[Chatbot] No authenticated user ID found; chatbot functionality is disabled.");
        return;
    }

    // Initialize State Storage Scope
    ChatStore.init(userId);

    const WELCOME_TEXT = "Hello! I'm your Smart Todo Assistant. I can help you add, delete, or list tasks, manage calendar events, read active alerts, and change themes using voice commands.";

    // ==========================================
    // VOICE STATE MACHINE & CORE CONFIGURATION
    // ==========================================
    let finalTranscript = '';
    let interimTranscript = '';

    let silenceTimer = null;
    let stabilizationTimer = null;
    let maxDurationTimer = null;

    let lastSentTranscript = '';
    let lastSentTimestamp = 0;

    let currentVoiceState = 'idle';

    let pendingVoiceAbortController = null;

    const voiceState = {
        pendingConfirmation: null, // Ephemeral confirmation { action: 'Delete', targetId: '...' }
        confirmationTimer: null
    };

    const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    let recognition = null;

    /**
     * Transitions voice state machine cleanly and updates UI elements
     */
    const transitionVoiceState = (nextState) => {
        currentVoiceState = nextState;
        console.log(`[Voice State Machine] Transitioned to: ${nextState}`);

        if (!chatMicBtn || !chatMicWave) return;

        // Reset all voice-related classes from mic button and wave
        chatMicBtn.classList.remove('listening', 'capturing', 'processing', 'speaking', 'error');
        chatMicWave.classList.remove('active', 'frozen');

        // Add the current state as a class to mic button
        chatMicBtn.classList.add(nextState);

        switch (nextState) {
            case 'idle':
                clearAllVoiceTimers();
                chatInput.disabled = false;
                chatMicBtn.setAttribute('title', 'Speak Command');
                const idleIcon = chatMicBtn.querySelector('span');
                if (idleIcon) idleIcon.textContent = 'mic';
                break;

            case 'listening':
                chatInput.disabled = true;
                chatMicBtn.setAttribute('title', 'Listening... Speak now');
                const listeningIcon = chatMicBtn.querySelector('span');
                if (listeningIcon) listeningIcon.textContent = 'settings_voice';
                break;

            case 'capturing':
                chatInput.disabled = true;
                chatMicWave.classList.add('active');
                chatMicBtn.setAttribute('title', 'Capturing voice...');
                const capturingIcon = chatMicBtn.querySelector('span');
                if (capturingIcon) capturingIcon.textContent = 'settings_voice';
                break;

            case 'processing':
            case 'sending':
                chatInput.disabled = true;
                chatMicWave.classList.add('active', 'frozen');
                chatMicBtn.setAttribute('title', 'Processing voice command...');
                const processingIcon = chatMicBtn.querySelector('span');
                if (processingIcon) processingIcon.textContent = 'hourglass_empty';
                break;

            case 'speaking':
                chatInput.disabled = false;
                chatMicBtn.setAttribute('title', 'Assistant speaking...');
                const speakingIcon = chatMicBtn.querySelector('span');
                if (speakingIcon) speakingIcon.textContent = 'volume_up';
                break;

            case 'error':
                clearAllVoiceTimers();
                chatInput.disabled = false;
                chatMicBtn.setAttribute('title', 'Voice command failed');
                const errorIcon = chatMicBtn.querySelector('span');
                if (errorIcon) errorIcon.textContent = 'mic';
                break;
        }

        // Sync Mute Toggle UI
        const voiceEnabled = localStorage.getItem('chat_voice_enabled') !== 'false';
        if (chatVoiceToggle) {
            const speakerIcon = chatVoiceToggle.querySelector('span');
            if (!voiceEnabled) {
                chatVoiceToggle.classList.add('muted');
                if (speakerIcon) speakerIcon.textContent = 'volume_off';
            } else {
                chatVoiceToggle.classList.remove('muted');
                if (speakerIcon) speakerIcon.textContent = 'volume_up';
            }
        }
    };

    /**
     * Clears all active voice-related timers
     */
    const clearAllVoiceTimers = () => {
        if (silenceTimer) clearTimeout(silenceTimer);
        if (stabilizationTimer) clearTimeout(stabilizationTimer);
        if (maxDurationTimer) clearTimeout(maxDurationTimer);
    };

    /**
     * Resets internal voice capture buffers
     */
    const resetVoiceBuffers = () => {
        finalTranscript = '';
        interimTranscript = '';
    };

    /**
     * Finalizes the current voice transcript, stops speech capture, and dispatches the command.
     */
    const finalizeVoiceMessage = () => {
        clearAllVoiceTimers();

        const transcript = (finalTranscript + interimTranscript).trim();
        console.log('[STT] Finalizing voice message:', transcript);

        // Transition state to 'processing' before stopping so onend doesn't override it to 'idle'
        if (transcript) {
            transitionVoiceState('processing');
        }

        if (recognition) {
            try {
                recognition.stop();
            } catch (e) {
                console.warn('[STT] Error stopping recognition:', e);
            }
        }

        if (transcript) {
            handleVoiceCommand(transcript);
        } else {
            transitionVoiceState('idle');
        }
    };

    // ==========================================
    // SPEECH RECOGNITION (STT) GATEWAYS
    // ==========================================
    const initSpeechRecognition = () => {
        if (!SpeechRecognition) {
            if (chatMicBtn) {
                chatMicBtn.disabled = true;
                chatMicBtn.setAttribute('title', 'Voice commands not supported in this browser');
            }
            return;
        }

        recognition = new SpeechRecognition();
        recognition.continuous = false;
        recognition.interimResults = true;
        recognition.maxAlternatives = 1;
        recognition.lang = navigator.language || 'en-US';

        recognition.onstart = () => {
            transitionVoiceState('listening');

            // Start the maximum duration watchdog timer (30 seconds limit)
            maxDurationTimer = setTimeout(() => {
                console.warn('[STT] Max voice capturing duration (30s) reached. Auto-finalizing.');
                finalizeVoiceMessage();
            }, 30000);
        };

        recognition.onspeechstart = () => {
            if (currentVoiceState === 'listening') {
                transitionVoiceState('capturing');
            }
        };

        recognition.onsoundstart = () => {
            if (currentVoiceState === 'listening') {
                transitionVoiceState('capturing');
            }
        };

        recognition.onresult = (event) => {
            transitionVoiceState('capturing');

            if (silenceTimer) clearTimeout(silenceTimer);
            if (stabilizationTimer) clearTimeout(stabilizationTimer);

            interimTranscript = '';

            for (let i = event.resultIndex; i < event.results.length; i++) {
                const result = event.results[i];
                const transcript = result[0].transcript;

                if (result.isFinal) {
                    finalTranscript += transcript + ' ';
                } else {
                    interimTranscript += transcript;
                }
            }

            chatInput.value = (finalTranscript + interimTranscript).trim();
            chatMessages.scrollTop = chatMessages.scrollHeight;

            silenceTimer = setTimeout(() => {
                stabilizationTimer = setTimeout(() => {
                    finalizeVoiceMessage();
                }, 300);
            }, 3500);
        };

        recognition.onerror = (event) => {
            clearAllVoiceTimers();
            console.error('[SpeechRecognition Error]', event.error);

            if (event.error === 'not-allowed') {
                window.ToastService?.showToast("Microphone Blocked", "Please grant microphone permissions in your browser address bar.", "error");
                alert('Microphone permission denied. Enable microphone access in browser settings.');
            } else if (event.error === 'network') {
                window.ToastService?.showToast("Voice Connection Failed", "Speech recognition failed to connect to Google's servers. Try using Microsoft Edge for more stable offline recognition.", "warning");
            } else if (event.error !== 'aborted') {
                window.ToastService?.showToast("Voice Command Failed", `Speech recognition error: ${event.error}`, "error");
            }

            transitionVoiceState('error');
            setTimeout(() => {
                if (currentVoiceState === 'error') {
                    transitionVoiceState('idle');
                }
            }, 1500);
        };

        recognition.onend = () => {
            clearAllVoiceTimers();
            if (currentVoiceState === 'listening' || currentVoiceState === 'capturing') {
                transitionVoiceState('idle');
            }
        };
    };

    const startVoiceRecognition = () => {
        if (!recognition) return;
        if (window.speechSynthesis) window.speechSynthesis.cancel();

        resetVoiceBuffers();
        chatInput.value = '';

        try {
            recognition.start();
        } catch (err) {
            console.warn('[STT] Failed to start voice recognition:', err);
        }
    };

    const toggleListening = () => {
        if (currentVoiceState === 'idle') {
            startVoiceRecognition();
        } else {
            // Cancel everything and go idle cleanly
            if (recognition) {
                try {
                    recognition.abort();
                } catch (e) { }
            }
            clearAllVoiceTimers();
            resetVoiceBuffers();
            chatInput.value = '';
            transitionVoiceState('idle');
        }
    };

    // ==========================================
    // EPHEMERAL VOICE CONFIRMATION HANDLING
    // ==========================================
    const clearConfirmationState = () => {
        if (voiceState.confirmationTimer) {
            clearTimeout(voiceState.confirmationTimer);
            voiceState.confirmationTimer = null;
        }
        voiceState.pendingConfirmation = null;
    };

    const setConfirmationState = (payload) => {
        clearConfirmationState();
        voiceState.pendingConfirmation = payload;

        // Ephemeral validation confirms expire strictly in 30 seconds
        voiceState.confirmationTimer = setTimeout(() => {
            if (voiceState.pendingConfirmation === payload) {
                clearConfirmationState();
                appendMessageNode('bot', "Confirmation timeout. Operation cancelled.", null, false);
                speakBotResponse("Confirmation timeout.");
            }
        }, 30000);
    };

    const handleVoiceCommand = (transcript) => {
        if (voiceState.pendingConfirmation) {
            const txt = transcript.toLowerCase();
            const isYes = /\b(yes|yeah|confirm|sure|yup|ok|okay|do it|delete|clear)\b/i.test(txt);
            const isNo = /\b(no|nevermind|cancel|don't|stop|nope|nah)\b/i.test(txt);

            if (isYes) {
                const payload = voiceState.pendingConfirmation;
                clearConfirmationState();
                sendVoiceMessage(transcript, payload.action, payload.targetId);
                return;
            } else if (isNo) {
                clearConfirmationState();
                appendMessageNode('bot', "Cancelled.", null, true);
                speakBotResponse("Cancelled.");
                transitionVoiceState('idle');
                return;
            }
            // If they said something completely different, clear the confirmation and process it as a new intent
            clearConfirmationState();
        }

        sendVoiceMessage(transcript);
    };

    // ==========================================
    // SERVER DISPATCH PIPELINE
    // ==========================================
    const sendVoiceMessage = async (text, confirmAction = null, confirmTargetId = null) => {
        appendMessageNode('user', text, null, true);
        chatInput.value = '';

        const typingId = appendTypingIndicator();

        try {
            // Abort outstanding request
            if (pendingVoiceAbortController) {
                pendingVoiceAbortController.abort();
            }

            pendingVoiceAbortController = new AbortController();

            const response = await fetch('/api/chat/message', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    message: text,
                    conversationId: "default",
                    confirmAction: confirmAction,
                    confirmTargetId: confirmTargetId
                }),
                signal: pendingVoiceAbortController.signal
            });

            if (!response.ok) {
                const errData = await response.json().catch(() => ({}));
                throw new Error(errData.message || 'Server error');
            }

            const result = await response.json();
            removeTypingIndicator(typingId);

            // Append bot text
            appendMessageNode('bot', result.message, result.trace, true);

            // Handle silent dynamic theme triggers instantly
            if (result.data && result.data.action === "theme") {
                const themeVal = result.data.value;
                document.documentElement.setAttribute('data-theme', themeVal);
                localStorage.setItem('theme', themeVal);
                window.ToastService?.showToast("Theme Preference", `Switched to ${themeVal} mode.`, "success");
            }

            // Reset voice buffers
            resetVoiceBuffers();

            // Speak response safely
            const speakString = (result.data && result.data.spoken) ? result.data.spoken : result.message;
            speakBotResponse(speakString, result.data && result.data.requiresConfirmation ? result.data.actionPayload : null);

        } catch (err) {
            removeTypingIndicator(typingId);
            if (err.name !== 'AbortError') {
                console.error('[Voice Send Error]', err);
                appendMessageNode('bot', "I'm having trouble connecting to the task backend. Please try again.", null, false);
                speakBotResponse("Connection error.");
            }
            transitionVoiceState('error');
            setTimeout(() => {
                if (currentVoiceState === 'error') {
                    transitionVoiceState('idle');
                }
            }, 1000);
        }
    };

    // ==========================================
    // SPEECH SYNTHESIS (TTS) GATEWAYS
    // ==========================================
    const speakBotResponse = (text, pendingConfirmationPayload = null) => {
        const voiceEnabled = localStorage.getItem('chat_voice_enabled') !== 'false';

        // Save confirmation payload if present
        if (pendingConfirmationPayload) {
            setConfirmationState(pendingConfirmationPayload);
        }

        if (!voiceEnabled || !window.speechSynthesis) {
            transitionVoiceState('idle');
            // If voice enabled is false but we have pending confirmation, we still auto-restart mic hands-free!
            if (pendingConfirmationPayload) {
                setTimeout(() => {
                    startVoiceRecognition();
                }, 100);
            }
            return;
        }

        // Cancel outstanding queue items safely
        window.speechSynthesis.cancel();

        // Convert list format dashes/newlines into pleasant semantic speech pauses
        const cleanText = text
            .replace(/\n\s*-\s*/g, '. ')
            .replace(/\n/g, '. ')
            .replace(/([#*`\-_[\]{}()<>])/g, '')
            .trim();

        const utterance = new SpeechSynthesisUtterance(cleanText);

        utterance.onstart = () => {
            transitionVoiceState('speaking');
        };

        const onSpeechEnd = () => {
            transitionVoiceState('idle');

            // Hands-Free Auto-Activation Flow for ephemeral confirmations
            if (voiceState.pendingConfirmation) {
                setTimeout(() => {
                    if (voiceState.pendingConfirmation) {
                        startVoiceRecognition();
                    }
                }, 100);
            }
        };

        utterance.onend = onSpeechEnd;
        utterance.onerror = (e) => {
            console.error('[TTS Error]', e);
            onSpeechEnd();
        };

        window.speechSynthesis.speak(utterance);
    };

    // ==========================================
    // RENDER HISTORY & DOM CREATORS
    // ==========================================
    const renderHistory = () => {
        const typings = Array.from(chatMessages.querySelectorAll('.typing'));
        chatMessages.innerHTML = '';

        const messages = ChatStore.getMessages();

        if (messages.length === 0) {
            appendMessageNode('bot', WELCOME_TEXT, null, false);
        } else {
            messages.forEach(msg => {
                appendMessageNode(msg.sender, msg.text, msg.trace, false);
            });
        }

        typings.forEach(node => chatMessages.appendChild(node));
        chatMessages.scrollTop = chatMessages.scrollHeight;
    };

    const appendMessageNode = (sender, text, trace = null, save = true) => {
        const msgDiv = document.createElement('div');
        msgDiv.className = `message ${sender}`;

        const textWrapper = document.createElement('div');
        textWrapper.textContent = text;
        msgDiv.appendChild(textWrapper);

        chatMessages.appendChild(msgDiv);
        chatMessages.scrollTop = chatMessages.scrollHeight;

        if (save) {
            ChatStore.saveMessage(sender, text, trace);
        }
    };

    // Toggle Chat Panel visibility
    const togglePanel = (forceState = null) => {
        const currentlyOpen = chatPanel.classList.contains('open');
        const nextState = forceState !== null ? forceState : !currentlyOpen;

        if (nextState) {
            chatFab.classList.add('active');
            chatPanel.classList.add('open');
            chatInput.focus();
            ChatStore.setPanelState(true);

            setTimeout(() => {
                chatMessages.scrollTop = chatMessages.scrollHeight;
            }, 50);
        } else {
            chatFab.classList.remove('active');
            chatPanel.classList.remove('open');
            ChatStore.setPanelState(false);

            hideConfirmOverlay();
            if (window.speechSynthesis) window.speechSynthesis.cancel();
            clearConfirmationState();
        }
    };

    // ==========================================
    // EVENTS & INITIALIZERS
    // ==========================================
    ChatStore.onSync((data) => {
        if (data.type === 'history') {
            renderHistory();
        } else if (data.type === 'state') {
            togglePanel(data.isOpen);
        }
    });

    const savedState = ChatStore.getPanelState();
    if (savedState) {
        togglePanel(true);
    }

    // Initialize Voice components and settings
    initSpeechRecognition();

    // Set initial toggle state class
    transitionVoiceState(currentVoiceState);

    renderHistory();

    // Wire Click/Key Listeners
    chatFab.addEventListener('click', () => togglePanel());
    chatCloseBtn.addEventListener('click', () => togglePanel(false));

    chatMicBtn.addEventListener('click', toggleListening);

    chatVoiceToggle.addEventListener('click', () => {
        const currentlyEnabled = localStorage.getItem('chat_voice_enabled') !== 'false';
        const nextSetting = !currentlyEnabled;
        localStorage.setItem('chat_voice_enabled', nextSetting ? 'true' : 'false');

        if (!nextSetting && window.speechSynthesis) {
            window.speechSynthesis.cancel();
            if (currentVoiceState === 'speaking') {
                transitionVoiceState('idle');
            }
        }

        transitionVoiceState(currentVoiceState);
        window.ToastService?.showToast("Voice Synthesis", nextSetting ? "Speech responses enabled." : "Speech responses muted.", "info");
    });

    // Keyboard Toggle Shortcut (Ctrl + /)
    document.addEventListener('keydown', (e) => {
        if (e.ctrlKey && e.key === '/') {
            e.preventDefault();
            togglePanel();
        }
    });

    // Send Message Pipeline
    const handleSend = () => {
        const text = chatInput.value.trim();
        if (!text) return;

        // Halt any speech capture cleanly
        if (recognition) {
            try {
                recognition.abort();
            } catch (e) { }
        }
        clearAllVoiceTimers();
        resetVoiceBuffers();

        if (voiceState.pendingConfirmation) {
            const txt = text.toLowerCase();
            const isYes = /\b(yes|yeah|confirm|sure|yup|ok|okay|do it|delete|clear)\b/i.test(txt);
            const isNo = /\b(no|nevermind|cancel|don't|stop|nope|nah)\b/i.test(txt);

            if (isYes) {
                const payload = voiceState.pendingConfirmation;
                clearConfirmationState();
                sendVoiceMessage(text, payload.action, payload.targetId);
                return;
            } else if (isNo) {
                clearConfirmationState();
                appendMessageNode('bot', "Cancelled.", null, true);
                speakBotResponse("Cancelled.");
                transitionVoiceState('idle');
                return;
            }
            clearConfirmationState();
        }

        sendVoiceMessage(text);
    };

    chatSendBtn.addEventListener('click', handleSend);
    chatInput.addEventListener('keypress', (e) => {
        if (e.key === 'Enter') handleSend();
    });

    // --- Typing Indicators Helpers ---
    const appendTypingIndicator = () => {
        const id = 'typing-' + Date.now();
        const typingDiv = document.createElement('div');
        typingDiv.id = id;
        typingDiv.className = 'typing message bot';
        typingDiv.innerHTML = '<span></span><span></span><span></span>';
        chatMessages.appendChild(typingDiv);
        chatMessages.scrollTop = chatMessages.scrollHeight;
        return id;
    };

    const removeTypingIndicator = (id) => {
        const el = document.getElementById(id);
        if (el) el.remove();
    };

    // --- Custom Confirmation Overlay A11y & Controls ---
    const showConfirmOverlay = () => {
        if (!confirmOverlay) return;
        confirmOverlay.classList.add('show');
        confirmOverlay.setAttribute('aria-hidden', 'false');
        confirmCancelBtn.focus();

        confirmOverlay.addEventListener('keydown', handleOverlayFocusTrap);
    };

    const hideConfirmOverlay = () => {
        if (!confirmOverlay) return;
        confirmOverlay.classList.remove('show');
        confirmOverlay.setAttribute('aria-hidden', 'true');
        confirmOverlay.removeEventListener('keydown', handleOverlayFocusTrap);
        chatClearBtn.focus();
    };

    const handleOverlayFocusTrap = (e) => {
        if (e.key === 'Escape') {
            hideConfirmOverlay();
            e.preventDefault();
            return;
        }

        if (e.key === 'Tab') {
            const focusables = confirmOverlay.querySelectorAll('button');
            const first = focusables[0];
            const last = focusables[focusables.length - 1];

            if (e.shiftKey) {
                if (document.activeElement === first) {
                    last.focus();
                    e.preventDefault();
                }
            } else {
                if (document.activeElement === last) {
                    first.focus();
                    e.preventDefault();
                }
            }
        }
    };

    chatClearBtn.addEventListener('click', showConfirmOverlay);
    confirmCancelBtn.addEventListener('click', hideConfirmOverlay);
    confirmYesBtn.addEventListener('click', () => {
        ChatStore.clearHistory();
        hideConfirmOverlay();
        renderHistory();
    });
});
