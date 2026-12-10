package org.universaldisplay.client;

import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioTrack;
import android.os.SystemClock;
import java.util.ArrayDeque;

final class PcmPlayer implements AutoCloseable {
    private static final int SAMPLE_RATE = 48_000;
    private static final int MAX_QUEUED_BYTES = 38_400;
    private static final long MAX_PACKET_AGE_MS = 250;

    private final Object lock = new Object();
    private final ArrayDeque<Packet> pending = new ArrayDeque<>();
    private int queuedBytes;
    private long generation;
    private boolean started;
    private boolean closed;

    static int minimumBufferBytes() {
        return AudioTrack.getMinBufferSize(SAMPLE_RATE, AudioFormat.CHANNEL_OUT_STEREO, AudioFormat.ENCODING_PCM_16BIT);
    }

    void submit(byte[] payload) {
        synchronized (lock) {
            if (closed) {
                return;
            }
            while (queuedBytes + payload.length > MAX_QUEUED_BYTES) {
                queuedBytes -= pending.removeFirst().bytes.length;
            }
            pending.addLast(new Packet(payload));
            queuedBytes += payload.length;
            if (!started) {
                started = true;
                new Thread(this::play, "UniversalDisplay-PCM").start();
            }
            lock.notifyAll();
        }
    }

    void reset() {
        synchronized (lock) {
            dropPending();
            lock.notifyAll();
        }
    }

    @Override
    public void close() {
        synchronized (lock) {
            closed = true;
            dropPending();
            lock.notifyAll();
        }
    }

    private void dropPending() {
        pending.clear();
        queuedBytes = 0;
        generation++;
    }

    private void play() {
        AudioTrack track = null;
        Packet packet = null;
        long playingGeneration = 0;
        int offset = 0;
        boolean unavailable = false;
        try {
            while (true) {
                boolean reset;
                synchronized (lock) {
                    while (!closed && generation == playingGeneration && packet == null && pending.isEmpty()) {
                        lock.wait();
                    }
                    if (closed) {
                        return;
                    }
                    reset = generation != playingGeneration;
                    if (reset) {
                        playingGeneration = generation;
                        packet = null;
                    } else if (packet == null) {
                        packet = pending.removeFirst();
                        queuedBytes -= packet.bytes.length;
                        offset = 0;
                    }
                }

                if (reset) {
                    release(track);
                    track = null;
                    unavailable = false;
                    continue;
                }
                if (unavailable || SystemClock.elapsedRealtime() - packet.arrivedAt > MAX_PACKET_AGE_MS) {
                    packet = null;
                    continue;
                }
                try {
                    if (track == null) {
                        track = openTrack();
                        track.play();
                    }
                    int written = track.write(packet.bytes, offset, packet.bytes.length - offset, AudioTrack.WRITE_NON_BLOCKING);
                    if (written < 0) {
                        throw new IllegalStateException("PCM playback failed");
                    }
                    offset += written;
                    if (offset == packet.bytes.length) {
                        packet = null;
                    } else if (written == 0) {
                        synchronized (lock) {
                            if (!closed && generation == playingGeneration) {
                                lock.wait(8);
                            }
                        }
                    }
                } catch (RuntimeException deviceError) {
                    release(track);
                    track = null;
                    packet = null;
                    unavailable = true;
                }
            }
        } catch (InterruptedException stopped) {
            Thread.currentThread().interrupt();
        } finally {
            release(track);
        }
    }

    private static AudioTrack openTrack() {
        int minimum = minimumBufferBytes();
        if (minimum <= 0) {
            throw new IllegalStateException("PCM playback is unavailable");
        }
        return new AudioTrack.Builder()
            .setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
                .setContentType(AudioAttributes.CONTENT_TYPE_MOVIE).build())
            .setAudioFormat(new AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                .setSampleRate(SAMPLE_RATE).setChannelMask(AudioFormat.CHANNEL_OUT_STEREO).build())
            .setTransferMode(AudioTrack.MODE_STREAM)
            .setBufferSizeInBytes(Math.max(minimum, 9_600))
            .build();
    }

    private static void release(AudioTrack track) {
        if (track != null) {
            try {
                if (track.getPlayState() == AudioTrack.PLAYSTATE_PLAYING) {
                    track.pause();
                }
                track.flush();
            } catch (RuntimeException unavailable) {
                // The device or route may have gone away.
            } finally {
                track.release();
            }
        }
    }

    private static final class Packet {
        final byte[] bytes;
        final long arrivedAt = SystemClock.elapsedRealtime();

        Packet(byte[] bytes) {
            this.bytes = bytes;
        }
    }
}
