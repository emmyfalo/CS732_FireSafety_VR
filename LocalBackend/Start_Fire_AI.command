#!/bin/bash
# Double-click this file to start the local AI for the VR Fire Safety Training.
cd "$(dirname "$0")"
echo "Starting Ollama..."
open -a Ollama 2>/dev/null
sleep 5
IP=$(ipconfig getifaddr en0 2>/dev/null || ipconfig getifaddr en1 2>/dev/null)
echo "http://$IP:8000/ask" > mac_ip.txt
echo "This Mac's address for the headset: http://$IP:8000/ask"
python3 fire_server.py
