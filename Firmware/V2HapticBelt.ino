String input = "";
int intensityLeft = 0;
int intensityNW = 0;
int intensityNE = 0;
int intensityRight = 0;

void setup() {
  Serial.begin(9600);
  
  pinMode(12, OUTPUT);
  pinMode(11, OUTPUT);
  pinMode(10, OUTPUT);
  pinMode(9, OUTPUT);
}

void loop() {
  while (Serial.available() > 0) {
    char c = Serial.read();
    if (c == '\n') {
      parseInput(input);
      input = "";
    } else {
      input += c;
    }
  }
}

void parseInput(String data) {
  // Example format: "-90:0;-30:100;30:0;90:0;"
  int start = 0;
  while (start < data.length()) {
    int colonIndex = data.indexOf(':', start);
    int semicolonIndex = data.indexOf(';', start);

    if (colonIndex == -1 || semicolonIndex == -1) break;

    String angleStr = data.substring(start, colonIndex);
    String intensityStr = data.substring(colonIndex + 1, semicolonIndex);

    int angle = angleStr.toInt();
    int intensity = intensityStr.toInt();

    switch (angle) {
      case -90: intensityLeft = intensity; analogWrite(12, intensity); break;
      case -30: intensityNW = intensity;  analogWrite(11, intensity); break;
      case 30:  intensityNE = intensity;  analogWrite(10, intensity); break;
      case 90:  intensityRight = intensity; analogWrite(9, intensity); break;
    }

    start = semicolonIndex + 1;
  }
}
