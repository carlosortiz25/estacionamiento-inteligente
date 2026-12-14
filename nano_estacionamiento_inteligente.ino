/*
  ESTACIONAMIENTO INTELIGENTE - Arduino Nano

  Hardware:
    - 4 sensores ultrasonicos HC-SR04 (uno por plaza)
    - Servomotor (barrera de entrada)
    - Pantalla LCD 20x4 con modulo I2C
    - Pulsador de entrada
    - DIP switch de 4 posiciones (ocupar/liberar cada plaza a mano)
    - 4 LEDs (uno por plaza), conectados directo a los pines del Nano

  Comunicacion con la aplicacion de Windows (9600 baudios, un mensaje por linea):
    Nano -> PC:   P1:0,P2:1,P3:0,P4:0   (1 = plaza ocupada, 0 = libre)
                  ENTRADA               (se presiono el pulsador)
                  DIP:1,0,0,1           (se movio un interruptor del DIP; solo en modo manual)
    PC -> Nano:   ABRIR                 (sube la barrera)
                  CERRAR                (baja la barrera)
                  LCD:texto             (texto para la 2da fila de la pantalla)
                  MANUAL:1 / MANUAL:0   (activa / desactiva el modo manual de plazas)
                  PLAZAS:1001           (estado de las plazas puesto desde la app, modo manual)

  Libreria necesaria: LiquidCrystal I2C (Servo y Wire ya vienen con el IDE)
*/

#include <Wire.h>
#include <LiquidCrystal_I2C.h>
#include <Servo.h>

// ---------------------------------------------------------------
//  Ajustes que quiza tengas que cambiar
// ---------------------------------------------------------------
const byte DIRECCION_LCD = 0x27;      // direccion I2C de la pantalla (0x27 o 0x3F)
const int  UMBRAL_CM = 10;            // una plaza esta ocupada si el sensor mide menos de esto
const int  ANGULO_CERRADA = 0;        // posicion del servo con la barrera abajo
const int  ANGULO_ABIERTA = 90;       // posicion del servo con la barrera arriba

// ---------------------------------------------------------------
//  Pines
// ---------------------------------------------------------------
const byte NUM_PLAZAS = 4;
const byte PIN_TRIG[NUM_PLAZAS] = { 2, 4, 6, 8 };   // TRIG de cada sensor
const byte PIN_ECHO[NUM_PLAZAS] = { 3, 5, 7, 9 };   // ECHO de cada sensor
const byte PIN_SERVO  = 10;
const byte PIN_BOTON  = 12;           // un lado a D12 y el otro a GND
// DIP switch. Solo funciona cuando el administrador activa el control manual en la app.
// Interruptor en ON = plaza ocupada, en OFF = plaza libre.
//   Interruptores 1 y 2 (A0, A1): un lado al pin y el otro a GND (usan la resistencia interna).
//   Interruptores 3 y 4 (A6, A7): un lado al pin y el otro a GND, y ademas una
//   resistencia EXTERNA de 10 kOhm entre el pin y 5V (A6 y A7 no tienen resistencia interna).
const byte PIN_DIP[NUM_PLAZAS] = { A0, A1, A6, A7 };

// Un LED por plaza, directo al pin: pin -> resistencia 220 Ohm -> pata larga del LED,
// y la pata corta del LED a GND.
// Con LED_ENCIENDE_OCUPADA = true el LED se enciende cuando la plaza esta ocupada.
// Ponlo en false si prefieres que se encienda cuando la plaza esta libre.
const byte PIN_LED[NUM_PLAZAS] = { A2, A3, 11, 13 };
const bool LED_ENCIENDE_OCUPADA = true;
// La pantalla usa A4 (SDA) y A5 (SCL)

// ---------------------------------------------------------------
//  Tiempos (milisegundos)
// ---------------------------------------------------------------
const unsigned long INTERVALO_SENSOR_MS = 60;     // se mide un sensor cada 60 ms
const unsigned long INTERVALO_ENVIO_MS = 500;     // se envia el estado de las plazas cada 0.5 s
const unsigned long INTERVALO_PANTALLA_MS = 250;  // se actualiza la pantalla cada 0.25 s
const unsigned long REBOTE_MS = 50;               // filtro de rebote del pulsador
const unsigned long BLOQUEO_ENTRADA_MS = 1500;    // minimo entre dos entradas
const byte LECTURAS_PARA_CAMBIAR = 3;             // lecturas seguidas para cambiar el estado de una plaza

// ---------------------------------------------------------------
//  Objetos y variables
// ---------------------------------------------------------------
LiquidCrystal_I2C lcd(DIRECCION_LCD, 20, 4);
Servo barrera;

bool ocupada[NUM_PLAZAS];             // estado de cada plaza segun los sensores
byte cambios[NUM_PLAZAS];             // lecturas seguidas distintas al estado actual
byte sensorActual = 0;
unsigned long ultimaLectura = 0;
unsigned long ultimoEnvio = 0;
unsigned long ultimaPantalla = 0;

bool barreraAbierta = false;
bool modoManual = false;              // true = las plazas las controla el DIP (y la app), no los sensores
bool manual[NUM_PLAZAS];              // estado de las plazas en modo manual
bool dipAnterior[NUM_PLAZAS];         // posicion anterior de cada interruptor

bool estadoBotonAnterior = HIGH;
unsigned long ultimoCambioBoton = 0;
unsigned long ultimaEntrada = 0;

char bufferSerie[40];                 // linea que se esta recibiendo de la PC
byte largoBuffer = 0;

char mensajeLCD[21] = "";             // texto enviado por la aplicacion
bool hayMensajeLCD = false;
char ultimaLinea[4][21];              // lo que hay escrito en cada fila de la pantalla

// ---------------------------------------------------------------
//  Sensores ultrasonicos
// ---------------------------------------------------------------

// Devuelve la distancia en centimetros (999 si no hay eco)
long leerDistanciaCm(byte trig, byte echo) {
  digitalWrite(trig, LOW);
  delayMicroseconds(2);
  digitalWrite(trig, HIGH);
  delayMicroseconds(10);
  digitalWrite(trig, LOW);

  long duracion = pulseIn(echo, HIGH, 25000UL);   // espera como maximo 25 ms
  if (duracion == 0) {
    return 999;
  }
  return duracion / 58;                           // microsegundos a centimetros
}

// Mide un sensor por turno. El estado de una plaza solo cambia cuando
// varias lecturas seguidas coinciden, para evitar parpadeos.
void leerSensores() {
  if (millis() - ultimaLectura < INTERVALO_SENSOR_MS) {
    return;
  }
  ultimaLectura = millis();

  long distancia = leerDistanciaCm(PIN_TRIG[sensorActual], PIN_ECHO[sensorActual]);
  bool lectura = (distancia < UMBRAL_CM);

  if (lectura != ocupada[sensorActual]) {
    cambios[sensorActual]++;
    if (cambios[sensorActual] >= LECTURAS_PARA_CAMBIAR) {
      ocupada[sensorActual] = lectura;
      cambios[sensorActual] = 0;
    }
  } else {
    cambios[sensorActual] = 0;
  }

  sensorActual++;
  if (sensorActual >= NUM_PLAZAS) {
    sensorActual = 0;
  }
}

// true si el interruptor del DIP esta en ON
bool dipEncendido(byte i) {
  if (PIN_DIP[i] == A6 || PIN_DIP[i] == A7) {
    return analogRead(PIN_DIP[i]) < 512;       // A6 y A7 solo leen analogico
  }
  return digitalRead(PIN_DIP[i]) == LOW;       // LOW = conectado a GND = ON
}

// En modo manual manda el DIP / la app; si no, mandan los sensores
bool plazaOcupada(byte i) {
  if (modoManual) {
    return manual[i];
  }
  return ocupada[i];
}

// Solo en modo manual: cuando se mueve un interruptor se actualiza esa plaza
// y se avisa a la aplicacion con  DIP:1,0,0,1
void revisarDip() {
  if (!modoManual) {
    return;
  }

  bool huboCambio = false;

  for (byte i = 0; i < NUM_PLAZAS; i++) {
    bool encendido = dipEncendido(i);
    if (encendido != dipAnterior[i]) {
      dipAnterior[i] = encendido;
      manual[i] = encendido;
      huboCambio = true;
    }
  }

  if (huboCambio) {
    Serial.print("DIP:");
    for (byte i = 0; i < NUM_PLAZAS; i++) {
      if (i > 0) {
        Serial.print(",");
      }
      Serial.print(manual[i] ? 1 : 0);
    }
    Serial.println();
  }
}

int contarLibres() {
  int libres = 0;
  for (byte i = 0; i < NUM_PLAZAS; i++) {
    if (!plazaOcupada(i)) {
      libres++;
    }
  }
  return libres;
}

// Envia a la aplicacion algo como  P1:0,P2:1,P3:0,P4:0
void enviarEstadoPlazas() {
  if (millis() - ultimoEnvio < INTERVALO_ENVIO_MS) {
    return;
  }
  ultimoEnvio = millis();

  for (byte i = 0; i < NUM_PLAZAS; i++) {
    if (i > 0) {
      Serial.print(",");
    }
    Serial.print("P");
    Serial.print(i + 1);
    Serial.print(":");
    Serial.print(plazaOcupada(i) ? 1 : 0);
  }
  Serial.println();
}

// ---------------------------------------------------------------
//  LEDs de cada plaza
// ---------------------------------------------------------------

// Cada LED sigue el estado de su plaza (sensor, DIP o app)
void actualizarLeds() {
  for (byte i = 0; i < NUM_PLAZAS; i++) {
    bool encender = (plazaOcupada(i) == LED_ENCIENDE_OCUPADA);
    digitalWrite(PIN_LED[i], encender ? HIGH : LOW);
  }
}

// ---------------------------------------------------------------
//  Barrera y pulsador
// ---------------------------------------------------------------

void abrirBarrera() {
  barrera.write(ANGULO_ABIERTA);
  barreraAbierta = true;
}

void cerrarBarrera() {
  barrera.write(ANGULO_CERRADA);
  barreraAbierta = false;
}

// Cuando se presiona el pulsador se avisa a la aplicacion con ENTRADA
void revisarBoton() {
  bool estado = digitalRead(PIN_BOTON);

  if (estado != estadoBotonAnterior && millis() - ultimoCambioBoton > REBOTE_MS) {
    ultimoCambioBoton = millis();
    estadoBotonAnterior = estado;

    // LOW = presionado (el pulsador conecta el pin a GND)
    if (estado == LOW && millis() - ultimaEntrada > BLOQUEO_ENTRADA_MS) {
      ultimaEntrada = millis();
      Serial.println("ENTRADA");
    }
  }
}

// ---------------------------------------------------------------
//  Pantalla LCD 20x4
// ---------------------------------------------------------------

// Escribe una fila completa (rellena con espacios) solo si el texto cambio
void escribirLinea(byte fila, const char* texto) {
  char linea[21];
  byte i = 0;

  while (i < 20 && texto[i] != '\0') {
    linea[i] = texto[i];
    i++;
  }
  while (i < 20) {
    linea[i] = ' ';
    i++;
  }
  linea[20] = '\0';

  if (strcmp(linea, ultimaLinea[fila]) != 0) {
    lcd.setCursor(0, fila);
    lcd.print(linea);
    strcpy(ultimaLinea[fila], linea);
  }
}

void actualizarPantalla() {
  if (millis() - ultimaPantalla < INTERVALO_PANTALLA_MS) {
    return;
  }
  ultimaPantalla = millis();

  char texto[21];

  // Fila 0: titulo
  escribirLinea(0, "  ESTACIONAMIENTO");

  // Sin plazas libres: el aviso tiene prioridad sobre cualquier otro mensaje
  if (contarLibres() == 0) {
    escribirLinea(1, "NO HAY PLAZAS");
    escribirLinea(2, "DISPONIBLES");
  } else {
    // Fila 1: mensaje de la aplicacion (o las plazas libres si todavia no llego ninguno)
    if (hayMensajeLCD) {
      escribirLinea(1, mensajeLCD);
    } else {
      snprintf(texto, sizeof(texto), "Libres: %d de %d", contarLibres(), NUM_PLAZAS);
      escribirLinea(1, texto);
    }

    // Fila 2: estado de cada plaza (L = libre, O = ocupada)
    snprintf(texto, sizeof(texto), "P1:%c P2:%c P3:%c P4:%c",
             plazaOcupada(0) ? 'O' : 'L', plazaOcupada(1) ? 'O' : 'L',
             plazaOcupada(2) ? 'O' : 'L', plazaOcupada(3) ? 'O' : 'L');
    escribirLinea(2, texto);
  }

  // Fila 3: estado de la barrera
  if (modoManual) {
    escribirLinea(3, barreraAbierta ? "MANUAL-Barrera ABIER" : "MANUAL-Barrera CERR");
  } else if (barreraAbierta) {
    escribirLinea(3, "Barrera: ABIERTA");
  } else {
    escribirLinea(3, "Barrera: CERRADA");
  }
}

// ---------------------------------------------------------------
//  Comunicacion serial con la aplicacion
// ---------------------------------------------------------------

// Guarda el texto que la aplicacion quiere mostrar (maximo 20 caracteres, solo ASCII)
void guardarMensajeLCD(const char* texto) {
  byte i = 0;

  while (i < 20 && texto[i] != '\0') {
    char c = texto[i];
    if (c < 32 || c > 126) {
      c = '?';
    }
    mensajeLCD[i] = c;
    i++;
  }
  mensajeLCD[i] = '\0';
  hayMensajeLCD = true;
}

void procesarComando(char* linea) {
  if (strcmp(linea, "ABRIR") == 0) {
    abrirBarrera();
  } else if (strcmp(linea, "CERRAR") == 0) {
    cerrarBarrera();
  } else if (strcmp(linea, "MANUAL:1") == 0) {
    // Al activar el modo manual se parte de lo que ven los sensores en ese momento
    for (byte i = 0; i < NUM_PLAZAS; i++) {
      manual[i] = ocupada[i];
      dipAnterior[i] = dipEncendido(i);
    }
    modoManual = true;
  } else if (strcmp(linea, "MANUAL:0") == 0) {
    modoManual = false;
  } else if (strncmp(linea, "PLAZAS:", 7) == 0) {
    for (byte i = 0; i < NUM_PLAZAS; i++) {
      char c = linea[7 + i];
      if (c == '0' || c == '1') {
        manual[i] = (c == '1');
      }
    }
  } else if (strncmp(linea, "LCD:", 4) == 0) {
    guardarMensajeLCD(linea + 4);
  }
}

// Junta los caracteres que llegan y procesa cada linea completa
void leerSerie() {
  while (Serial.available() > 0) {
    char c = Serial.read();

    if (c == '\n') {
      bufferSerie[largoBuffer] = '\0';
      if (largoBuffer > 0) {
        procesarComando(bufferSerie);
      }
      largoBuffer = 0;
    } else if (c != '\r') {
      if (largoBuffer < sizeof(bufferSerie) - 1) {
        bufferSerie[largoBuffer] = c;
        largoBuffer++;
      }
    }
  }
}

// ---------------------------------------------------------------
//  Programa principal
// ---------------------------------------------------------------

void setup() {
  Serial.begin(9600);

  for (byte i = 0; i < NUM_PLAZAS; i++) {
    pinMode(PIN_TRIG[i], OUTPUT);
    pinMode(PIN_ECHO[i], INPUT);
    if (PIN_DIP[i] != A6 && PIN_DIP[i] != A7) {
      pinMode(PIN_DIP[i], INPUT_PULLUP);       // A6 y A7 usan resistencia externa
    }
    pinMode(PIN_LED[i], OUTPUT);
    digitalWrite(PIN_LED[i], LOW);
    ocupada[i] = false;
    manual[i] = false;
    dipAnterior[i] = false;
    cambios[i] = 0;
  }

  pinMode(PIN_BOTON, INPUT_PULLUP);

  barrera.attach(PIN_SERVO);
  cerrarBarrera();

  for (byte f = 0; f < 4; f++) {
    ultimaLinea[f][0] = '\0';
  }

  lcd.init();
  lcd.backlight();
  escribirLinea(0, "  ESTACIONAMIENTO");
  escribirLinea(1, "Iniciando...");
  delay(1000);
}

void loop() {
  leerSerie();
  revisarBoton();
  leerSensores();
  revisarDip();
  actualizarLeds();
  enviarEstadoPlazas();
  actualizarPantalla();
}
