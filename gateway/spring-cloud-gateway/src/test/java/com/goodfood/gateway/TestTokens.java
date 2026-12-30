package com.goodfood.gateway;

import com.nimbusds.jose.JOSEException;
import com.nimbusds.jose.JWSAlgorithm;
import com.nimbusds.jose.JWSHeader;
import com.nimbusds.jose.crypto.RSASSASigner;
import com.nimbusds.jose.jwk.JWKSet;
import com.nimbusds.jose.jwk.RSAKey;
import com.nimbusds.jose.jwk.gen.RSAKeyGenerator;
import com.nimbusds.jwt.JWTClaimsSet;
import com.nimbusds.jwt.SignedJWT;
import java.time.Duration;
import java.time.Instant;
import java.util.Date;
import java.util.List;
import java.util.Map;

/** Signe des jetons à la place de Keycloak, avec une clé tirée au hasard à chaque lancement des tests. */
final class TestTokens {

    static final String PUBLIC_URL = "http://localhost:8080";

    private static final RSAKey SIGNING_KEY = newSigningKey();

    private TestTokens() {
    }

    static String valid() {
        return sign(validClaims(), SIGNING_KEY);
    }

    /** Le rôle au même endroit que dans un jeton de Keycloak, ce que vérifie LoginThroughGatewayTest. */
    static String withRole(String role) {
        return sign(validClaims().claim("realm_access", Map.of("roles", List.of(role))), SIGNING_KEY);
    }

    /** Expiré depuis deux minutes : la gateway tolère une minute d'écart entre son horloge et celle de Keycloak. */
    static String expired() {
        return sign(validClaims().expirationTime(inMinutes(-2)), SIGNING_KEY);
    }

    static String signedByAnotherKey() {
        return sign(validClaims(), newSigningKey());
    }

    static String fromAnotherIssuer() {
        return sign(validClaims().issuer("http://unknown.example/realms/goodfood"), SIGNING_KEY);
    }

    static String forAnotherService() {
        return sign(validClaims().audience("order-service"), SIGNING_KEY);
    }

    static String withoutAudience() {
        return sign(validClaims().claim("aud", null), SIGNING_KEY);
    }

    /** La partie publique de la clé, dans le format que la gateway lit chez Keycloak. */
    static String publishedKeys() {
        return new JWKSet(SIGNING_KEY.toPublicJWK()).toString();
    }

    static RSAKey newSigningKey() {
        try {
            return new RSAKeyGenerator(2048).generate();
        } catch (JOSEException e) {
            throw new IllegalStateException(e);
        }
    }

    private static JWTClaimsSet.Builder validClaims() {
        return new JWTClaimsSet.Builder()
                .issuer(PUBLIC_URL + "/realms/goodfood")
                .audience("spring-cloud-gateway")
                .subject("demo-client")
                .expirationTime(inMinutes(5));
    }

    private static Date inMinutes(int minutes) {
        return Date.from(Instant.now().plus(Duration.ofMinutes(minutes)));
    }

    private static String sign(JWTClaimsSet.Builder claims, RSAKey key) {
        SignedJWT token = new SignedJWT(new JWSHeader(JWSAlgorithm.RS256), claims.build());
        try {
            token.sign(new RSASSASigner(key));
        } catch (JOSEException e) {
            throw new IllegalStateException(e);
        }
        return token.serialize();
    }
}
