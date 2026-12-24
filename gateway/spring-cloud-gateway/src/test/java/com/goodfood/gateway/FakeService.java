package com.goodfood.gateway;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpServer;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;

/** Remplace chaque service et Keycloak par un serveur HTTP, qui répond toujours 200 et note la dernière requête reçue. */
enum FakeService {
    CATALOG, ORDER, PAYMENT, DELIVERY, SAGA, KEYCLOAK;

    private static final String KEYS_PATH = "/realms/goodfood/protocol/openid-connect/certs";

    private final HttpServer server = startServer();
    private volatile HttpExchange lastRequest;

    String address() {
        return "http://127.0.0.1:" + server.getAddress().getPort();
    }

    String lastPath() {
        return lastRequest.getRequestURI().getPath();
    }

    String lastHeader(String name) {
        return lastRequest.getRequestHeaders().getFirst(name);
    }

    private HttpServer startServer() {
        try {
            HttpServer httpServer = HttpServer.create(new InetSocketAddress(InetAddress.getLoopbackAddress(), 0), 0);
            httpServer.createContext("/", this::answer);
            httpServer.start();
            return httpServer;
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }

    private void answer(HttpExchange request) throws IOException {
        lastRequest = request;
        boolean keysRequested = request.getRequestURI().getPath().equals(KEYS_PATH);
        byte[] body = (keysRequested ? TestTokens.publishedKeys() : "{}").getBytes(StandardCharsets.UTF_8);
        request.getResponseHeaders().set("Content-Type", "application/json");
        request.sendResponseHeaders(200, body.length);
        request.getResponseBody().write(body);
        request.close();
    }
}
