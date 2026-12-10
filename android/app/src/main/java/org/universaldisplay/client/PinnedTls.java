package org.universaldisplay.client;

import java.io.IOException;
import java.net.Socket;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.ArrayList;
import java.util.List;
import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLException;
import javax.net.ssl.SSLSocket;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;

final class PinnedTls {
    private PinnedTls() { }

    static SSLSocket wrap(Socket connection, ConnectionTarget target) throws GeneralSecurityException, IOException {
        SSLContext context = SSLContext.getInstance("TLS");
        context.init(null, new TrustManager[]{new LeafPinTrust(target.pinBytes())}, null);
        SSLSocket tls = (SSLSocket) context.getSocketFactory()
            .createSocket(connection, target.address.getHostAddress(), target.port, true);
        List<String> protocols = new ArrayList<>(2);
        for (String protocol : tls.getSupportedProtocols()) {
            if (protocol.equals("TLSv1.2") || protocol.equals("TLSv1.3")) {
                protocols.add(protocol);
            }
        }
        if (protocols.isEmpty()) {
            tls.close();
            throw new SSLException("TLS 1.2 or newer is unavailable");
        }
        tls.setEnabledProtocols(protocols.toArray(new String[0]));
        return tls;
    }

    private static final class LeafPinTrust implements X509TrustManager {
        private final byte[] pin;

        LeafPinTrust(byte[] pin) {
            this.pin = pin;
        }

        @Override
        public void checkServerTrusted(X509Certificate[] chain, String authType) throws CertificateException {
            if (chain == null || chain.length == 0) {
                throw new CertificateException("Missing server certificate");
            }
            X509Certificate leaf = chain[0];
            leaf.checkValidity();
            try {
                byte[] observed = MessageDigest.getInstance("SHA-256").digest(leaf.getEncoded());
                if (!MessageDigest.isEqual(pin, observed)) {
                    throw new CertificateException("Unexpected server certificate");
                }
            } catch (NoSuchAlgorithmException error) {
                throw new CertificateException("SHA-256 is unavailable", error);
            }
        }

        @Override
        public void checkClientTrusted(X509Certificate[] chain, String authType) throws CertificateException {
            throw new CertificateException("Client certificates are outside this protocol");
        }

        @Override
        public X509Certificate[] getAcceptedIssuers() {
            return new X509Certificate[0];
        }
    }
}
