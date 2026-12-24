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

/** Signe des jetons à la place de Keycloak, avec une clé tirée au hasard à chaque lancement des tests. */
final class TestTokens {

    static final String PUBLIC_URL = "http://localhost:8080";

    private static final RSAKey SIGNING_KEY = newSigningKey();

    private TestTokens() {
    }

    static String valid() {
        JWTClaimsSet claims = new JWTClaimsSet.Builder()
                .issuer(PUBLIC_URL + "/realms/goodfood")
                .subject("demo-client")
                .expirationTime(Date.from(Instant.now().plus(Duration.ofMinutes(5))))
                .build();
        SignedJWT token = new SignedJWT(new JWSHeader(JWSAlgorithm.RS256), claims);
        try {
            token.sign(new RSASSASigner(SIGNING_KEY));
        } catch (JOSEException e) {
            throw new IllegalStateException(e);
        }
        return token.serialize();
    }

    /** La partie publique de la clé, dans le format que la gateway lit chez Keycloak. */
    static String publishedKeys() {
        return new JWKSet(SIGNING_KEY.toPublicJWK()).toString();
    }

    private static RSAKey newSigningKey() {
        try {
            return new RSAKeyGenerator(2048).generate();
        } catch (JOSEException e) {
            throw new IllegalStateException(e);
        }
    }
}
