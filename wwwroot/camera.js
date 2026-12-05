(() => {
    let stream;
    let recorder;
    let recordingChunks = [];
    let recordingTooLarge = false;

    const maxPhotoBytes = 15 * 1024 * 1024;
    const maxVideoBytes = 200 * 1024 * 1024;

    function cameraError(error) {
        switch (error.name) {
            case "NotAllowedError":
            case "PermissionDeniedError":
                return "L'accès à la caméra est bloqué. Autorisez la caméra dans les paramètres de votre navigateur.";
            case "NotFoundError":
            case "DevicesNotFoundError":
                return "Aucune caméra n'a été détectée sur cet appareil.";
            case "NotReadableError":
            case "TrackStartError":
                return "La caméra est déjà utilisée par une autre application.";
            case "OverconstrainedError":
                return "La caméra de cet appareil n'est pas compatible.";
            default:
                return "Impossible d'ouvrir la caméra. Vérifiez qu'elle est disponible et que le site est en HTTPS ou sur localhost.";
        }
    }

    async function upload(blob, fileName, playerName, title) {
        if (blob.size === 0) {
            throw new Error("La capture est vide. Veuillez réessayer.");
        }
        const maxBytes = blob.type.startsWith("image/") ? maxPhotoBytes : maxVideoBytes;
        if (blob.size > maxBytes) {
            throw new Error(blob.type.startsWith("image/")
                ? "La photo dépasse la limite de 15 Mo."
                : "La vidéo dépasse la limite de 200 Mo.");
        }

        const form = new FormData();
        form.append("playerName", playerName);
        form.append("title", title);
        form.append("file", blob, fileName);

        const response = await fetch("/api/media/capture", { method: "POST", body: form });
        if (!response.ok) {
            const result = await response.json().catch(() => null);
            throw new Error(result?.error || "Impossible d'enregistrer la capture.");
        }
    }

    window.playerCamera = {
        async startCamera(video) {
            if (!navigator.mediaDevices?.getUserMedia) {
                throw new Error("La caméra n'est pas disponible. Ouvrez le site sur localhost ou en HTTPS avec un navigateur récent.");
            }

            try {
                stream = await navigator.mediaDevices.getUserMedia({
                    video: { facingMode: { ideal: "environment" }, width: { ideal: 1920 }, height: { ideal: 1080 } },
                    audio: false
                });
                video.srcObject = stream;
                await video.play();
            } catch (error) {
                throw new Error(cameraError(error));
            }
        },

        async capturePhoto(video, playerName, title) {
            if (!stream || video.videoWidth === 0 || video.videoHeight === 0) {
                throw new Error("La caméra n'est pas prête. Veuillez patienter et réessayer.");
            }

            const canvas = document.createElement("canvas");
            canvas.width = video.videoWidth;
            canvas.height = video.videoHeight;
            canvas.getContext("2d").drawImage(video, 0, 0);

            const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/jpeg", 0.9));
            if (!blob) {
                throw new Error("Impossible de prendre la photo. Veuillez réessayer.");
            }

            await upload(blob, `photo-${Date.now()}.jpg`, playerName, title);
        },

        startRecording() {
            if (!stream || !window.MediaRecorder) {
                throw new Error("L'enregistrement vidéo n'est pas pris en charge par ce navigateur.");
            }

            const mimeType = ["video/webm;codecs=vp9", "video/webm;codecs=vp8", "video/webm", "video/mp4"]
                .find(type => MediaRecorder.isTypeSupported(type));
            recorder = mimeType ? new MediaRecorder(stream, { mimeType }) : new MediaRecorder(stream);
            recordingChunks = [];
            recordingTooLarge = false;

            recorder.ondataavailable = event => {
                if (event.data.size > 0) {
                    recordingChunks.push(event.data);
                    const recordedSize = recordingChunks.reduce((total, chunk) => total + chunk.size, 0);
                    if (recordedSize > maxVideoBytes) {
                        recordingTooLarge = true;
                        recorder.stop();
                    }
                }
            };
            recorder.start(1000);
        },

        stopRecording(playerName, title) {
            if (recordingTooLarge && (!recorder || recorder.state !== "recording")) {
                recordingTooLarge = false;
                throw new Error("La vidéo dépasse la limite de 200 Mo.");
            }
            if (!recorder || recorder.state !== "recording") {
                throw new Error("Aucun enregistrement n'est en cours.");
            }

            const currentRecorder = recorder;
            return new Promise((resolve, reject) => {
                currentRecorder.onerror = () => reject(new Error("L'enregistrement vidéo a échoué."));
                currentRecorder.onstop = async () => {
                    recorder = null;
                    if (recordingTooLarge) {
                        recordingChunks = [];
                        reject(new Error("La vidéo dépasse la limite de 200 Mo."));
                        return;
                    }

                    try {
                        const type = currentRecorder.mimeType || "video/webm";
                        const extension = type.includes("mp4") ? "mp4" : "webm";
                        const blob = new Blob(recordingChunks, { type });
                        recordingChunks = [];
                        await upload(blob, `video-${Date.now()}.${extension}`, playerName, title);
                        resolve();
                    } catch (error) {
                        reject(error);
                    }
                };
                currentRecorder.stop();
            });
        },

        stopCamera(video) {
            if (recorder?.state === "recording") {
                recorder.onstop = null;
                recorder.stop();
            }
            recorder = null;
            recordingChunks = [];
            stream?.getTracks().forEach(track => track.stop());
            stream = null;
            if (video) {
                video.srcObject = null;
            }
        }
    };
})();
