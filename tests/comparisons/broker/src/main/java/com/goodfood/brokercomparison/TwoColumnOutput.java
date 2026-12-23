package com.goodfood.brokercomparison;

import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

/** L'écran de la démonstration : le temps, puis RabbitMQ à gauche et Kafka à droite. */
class TwoColumnOutput {

    private final MessageBroker left;
    private final MessageBroker right;
    private final List<String> leftSummary = new ArrayList<>();
    private final List<String> rightSummary = new ArrayList<>();
    private Instant start;

    TwoColumnOutput(MessageBroker left, MessageBroker right) {
        this.left = left;
        this.right = right;
    }

    void printHeader(String question) {
        System.out.println(question);
        printRow("temps", left.name(), right.name());
    }

    /** Le temps zéro. Les lignes d'avant, la préparation, s'affichent sans heure. */
    synchronized void startClock() {
        start = Instant.now();
    }

    synchronized void write(MessageBroker broker, String text) {
        String time = start == null ? "" : secondsSince(start);
        if (broker == left) {
            printRow(time, text, "");
        } else {
            printRow(time, "", text);
        }
    }

    synchronized void addToSummary(MessageBroker broker, String text) {
        List<String> summary = broker == left ? leftSummary : rightSummary;
        summary.add(text);
    }

    void printSummary() {
        int rows = Math.max(leftSummary.size(), rightSummary.size());
        for (int row = 0; row < rows; row++) {
            printRow("bilan", textAt(row, leftSummary), textAt(row, rightSummary));
        }
    }

    /** Un côté arrêté par une erreur a moins de lignes de bilan que l'autre. */
    private static String textAt(int row, List<String> summary) {
        return row < summary.size() ? summary.get(row) : "";
    }

    private static String secondsSince(Instant start) {
        double seconds = Duration.between(start, Instant.now()).toMillis() / 1000.0;
        return String.format(Locale.FRENCH, "%.1f s", seconds);
    }

    private static void printRow(String time, String leftText, String rightText) {
        String row = String.format("%7s | %-43s | %s", time, leftText, rightText);
        System.out.println(row.stripTrailing());
    }
}
