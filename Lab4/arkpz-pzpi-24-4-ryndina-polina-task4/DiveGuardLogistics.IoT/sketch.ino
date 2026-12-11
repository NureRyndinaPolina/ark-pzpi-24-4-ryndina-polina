#include <WiFi.h>
#include <HTTPClient.h>
#include <WiFiClientSecure.h>
#include <DHT.h>
#include <ArduinoJson.h>
#include <Preferences.h>

// Апаратні виводи ESP32
#define DHTPIN 15
#define DHTTYPE DHT22
#define LED_ALERT_PIN 2
#define LED_OK_PIN 4
#define BUZZER_PIN 5
#define BTN_NFC_PIN 18

DHT dht(DHTPIN, DHTTYPE);
Preferences preferences;

// Конфігураційні параметри (зберігаються в енергонезалежній пам'яті NVS)
String wifiSsid;
String wifiPass;
String serverBaseUrl;
String rackCode;
int telemetryIntervalSec;
bool lowPowerMode;

// Типові налаштування (Factory Defaults)
const char* DEFAULT_SSID = "Wokwi-GUEST";
const char* DEFAULT_PASS = "";
const char* DEFAULT_SERVER = "https://8fck86hf-7180.uks1.devtunnels.ms";
const char* DEFAULT_RACK = "RACK-A1";

unsigned long lastTelemetryTime = 0;
bool toggleNfcCard = false; // Перемикач між справною та простроченою NFC-міткою для тесту

void loadSettings() {
  preferences.begin("diveguard", false);
  wifiSsid = preferences.getString("ssid", DEFAULT_SSID);
  wifiPass = preferences.getString("pass", DEFAULT_PASS);
  serverBaseUrl = preferences.getString("server", DEFAULT_SERVER);
  rackCode = preferences.getString("rack", DEFAULT_RACK);
  telemetryIntervalSec = preferences.getInt("interval", 10);
  lowPowerMode = preferences.getBool("lowpower", false);
}

void saveSettings() {
  preferences.putString("ssid", wifiSsid);
  preferences.putString("pass", wifiPass);
  preferences.putString("server", serverBaseUrl);
  preferences.putString("rack", rackCode);
  preferences.putInt("interval", telemetryIntervalSec);
  preferences.putBool("lowpower", lowPowerMode);
  Serial.println("[CONFIG] Налаштування збережено в енергонезалежну пам'ять NVS.");
}

void resetToDefaults() {
  preferences.clear();
  preferences.end();
  loadSettings();
  saveSettings();
  Serial.println("[CONFIG] Виконано скидання налаштувань до значень за замовчуванням!");
}

void printHelpMenu() {
  Serial.println("\n=== МЕНЮ НАЛАШТУВАННЯ IoT-КЛІЄНТА DIVEGUARD ===");
  Serial.println("STATUS              - показати поточну конфігурацію");
  Serial.println("SET_RACK:<код>      - змінити код стелажа (напр. SET_RACK:RACK-B2)");
  Serial.println("SET_SERVER:<url>    - змінити адресу сервера");
  Serial.println("SET_INTERVAL:<сек>  - змінити інтервал телеметрії (напр. SET_INTERVAL:15)");
  Serial.println("POWER_SAVE:<0|1>    - увімкнути/вимкнути режим енергозбереження");
  Serial.println("RESET               - скинути налаштування до типових");
  Serial.println("REBOOT              - перезавантажити мікроконтролер ESP32");
  Serial.println("=================================================\n");
}

void processSerialCommands() {
  if (!Serial.available()) return;
  String cmd = Serial.readStringUntil('\n');
  cmd.trim();
  if (cmd.length() == 0) return;

  if (cmd == "STATUS") {
    Serial.println("--- Поточні параметри IoT-клієнта ---");
    Serial.println("Wi-Fi SSID: " + wifiSsid);
    Serial.println("Server URL: " + serverBaseUrl);
    Serial.println("Rack Code:  " + rackCode);
    Serial.println("Interval:   " + String(telemetryIntervalSec) + " сек");
    Serial.println("Low Power:  " + String(lowPowerMode ? "УВІМКНЕНО" : "ВИМКНЕНО"));
  } else if (cmd.startsWith("SET_RACK:")) {
    rackCode = cmd.substring(9);
    saveSettings();
  } else if (cmd.startsWith("SET_SERVER:")) {
    serverBaseUrl = cmd.substring(11);
    saveSettings();
  } else if (cmd.startsWith("SET_INTERVAL:")) {
    int val = cmd.substring(13).toInt();
    if (val >= 3) {
      telemetryIntervalSec = val;
      saveSettings();
    }
  } else if (cmd.startsWith("POWER_SAVE:")) {
    lowPowerMode = (cmd.substring(11) == "1");
    saveSettings();
  } else if (cmd == "RESET") {
    resetToDefaults();
  } else if (cmd == "REBOOT") {
    Serial.println("[SYSTEM] Перезавантаження ESP32...");
    delay(500);
    ESP.restart();
  } else {
    Serial.println("[ERROR] Невідома команда.");
    printHelpMenu();
  }
}

void connectWiFi() {
  if (WiFi.status() == WL_CONNECTED) return;
  Serial.print("[WIFI] Підключення до мережі " + wifiSsid);
  WiFi.begin(wifiSsid.c_str(), wifiPass.c_str());
  int attempts = 0;
  while (WiFi.status() != WL_CONNECTED && attempts < 20) {
    delay(400);
    Serial.print(".");
    attempts++;
  }
  if (WiFi.status() == WL_CONNECTED) {
    Serial.println("\n[WIFI] Підключено! IP-адреса: " + WiFi.localIP().toString());
  } else {
    Serial.println("\n[WIFI] Помилка підключення до мережі.");
  }
}

void triggerLocalAlarm(bool isAlert) {
  if (isAlert) {
    digitalWrite(LED_ALERT_PIN, HIGH);
    digitalWrite(LED_OK_PIN, LOW);
    tone(BUZZER_PIN, 1000, 300);
  } else {
    digitalWrite(LED_ALERT_PIN, LOW);
    digitalWrite(LED_OK_PIN, HIGH);
    noTone(BUZZER_PIN);
  }
}

void sendTelemetryData() {
  float temperature = dht.readTemperature();
  float humidity = dht.readHumidity();

  if (isnan(temperature) || isnan(humidity)) {
    Serial.println("[SENSOR] Помилка зчитування даних з датчика DHT22!");
    return;
  }

  // Локальна перевірка граничних норм мікроклімату (10..25 °C, 30..65 %)
  bool localAlert = (temperature < 10.0 || temperature > 25.0 || humidity < 30.0 || humidity > 65.0);
  triggerLocalAlarm(localAlert);

  StaticJsonDocument<256> doc;
  doc["rackCode"] = rackCode;
  doc["temperatureC"] = round(temperature * 10.0) / 10.0;
  doc["humidityPercent"] = round(humidity * 10.0) / 10.0;

  String jsonPayload;
  serializeJson(doc, jsonPayload);

  Serial.println("[TELEMETRY] Сформовано пакет: " + jsonPayload);

  if (WiFi.status() == WL_CONNECTED) {
    WiFiClientSecure client;
    client.setInsecure();
    HTTPClient http;

    String url = serverBaseUrl + "/api/Operations/telemetry";
    http.begin(client, url);
    http.addHeader("Content-Type", "application/json");

    int httpCode = http.POST(jsonPayload);
    if (httpCode > 0) {
      String response = http.getString();
      Serial.println("[HTTP] Код відповіді: " + String(httpCode));
      Serial.println("[HTTP] Відповідь сервера: " + response);
    } else {
      Serial.println("[HTTP] Помилка передавання: " + http.errorToString(httpCode));
    }
    http.end();
  }
}

void checkNfcEquipment() {
  // Почергово емулюємо зчитування справної (04A1B2C3D4E5F6) та простроченої (04FF9988776655) міток
  String nfcUid = toggleNfcCard ? "04FF9988776655" : "04A1B2C3D4E5F6";
  toggleNfcCard = !toggleNfcCard;

  Serial.println("\n[NFC] Зчитано мітку спорядження: " + nfcUid);

  if (WiFi.status() == WL_CONNECTED) {
    WiFiClientSecure client;
    client.setInsecure();
    HTTPClient http;

    String url = serverBaseUrl + "/api/Equipment/nfc/" + nfcUid;
    http.begin(client, url);

    int httpCode = http.GET();
    if (httpCode == 200) {
      String payload = http.getString();
      Serial.println("[NFC-CHECK] Відповідь сервера: " + payload);

      StaticJsonDocument<512> respDoc;
      deserializeJson(respDoc, payload);
      bool isReady = respDoc["isReadyForDive"] | false;

      if (!isReady) {
        Serial.println("[ALARM] УВАГА! Спорядження заблоковане до видачі!");
        triggerLocalAlarm(true);
      } else {
        Serial.println("[OK] Спорядження придатне до експлуатації.");
        triggerLocalAlarm(false);
      }
    } else {
      Serial.println("[NFC-CHECK] Помилка запиту: " + String(httpCode));
    }
    http.end();
  }
}

void setup() {
  Serial.begin(115200);
  pinMode(LED_ALERT_PIN, OUTPUT);
  pinMode(LED_OK_PIN, OUTPUT);
  pinMode(BUZZER_PIN, OUTPUT);
  pinMode(BTN_NFC_PIN, INPUT_PULLUP);

  dht.begin();
  loadSettings();
  printHelpMenu();
  connectWiFi();
}

void loop() {
  processSerialCommands();

  // Обробка натискання кнопки імітації NFC-сканування
  if (digitalRead(BTN_NFC_PIN) == LOW) {
    delay(50);
    if (digitalRead(BTN_NFC_PIN) == LOW) {
      checkNfcEquipment();
      while (digitalRead(BTN_NFC_PIN) == LOW) delay(10);
    }
  }

  unsigned long currentMillis = millis();
  if (currentMillis - lastTelemetryTime >= (unsigned long)telemetryIntervalSec * 1000UL) {
    lastTelemetryTime = currentMillis;
    sendTelemetryData();

    if (lowPowerMode) {
      Serial.println("[POWER] Перехід у режим енергозбереження (Light Sleep) на " + String(telemetryIntervalSec) + " сек...");
      Serial.flush();
      esp_sleep_enable_timer_wakeup((uint64_t)telemetryIntervalSec * 1000000ULL);
      esp_light_sleep_start();
      Serial.println("[POWER] Пробудження контролера за таймером.");
    }
  }
}

