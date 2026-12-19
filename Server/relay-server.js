const { WebSocketServer } = require('ws');

const PORT = process.env.PORT || 8080;
const wss = new WebSocketServer({ port: PORT });
const rooms = new Map(); // roomCode -> Set<ws>

function send(ws, payload) {
  if (ws.readyState === 1) {
    ws.send(JSON.stringify(payload));
  }
}

wss.on('connection', (ws) => {
  ws.roomCode = null;
  ws.team = 'RED';

  ws.on('message', (raw) => {
    let msg;
    try {
      msg = JSON.parse(raw.toString());
    } catch {
      return send(ws, { type: 'error', message: 'Invalid JSON' });
    }

    if (msg.team) ws.team = String(msg.team).toUpperCase();

    if (msg.type === 'create' && msg.room) {
      const code = msg.room.toUpperCase();
      if (!rooms.has(code)) rooms.set(code, new Set());
      rooms.get(code).add(ws);
      ws.roomCode = code;
      return send(ws, { type: 'created', room: code, peerCount: rooms.get(code).size });
    }

    if (msg.type === 'join' && msg.room) {
      const code = msg.room.toUpperCase();
      const room = rooms.get(code);
      if (!room || room.size === 0) {
        return send(ws, { type: 'error', message: `Room ${code} not found` });
      }
      room.add(ws);
      ws.roomCode = code;
      send(ws, { type: 'joined', room: code, peerCount: room.size });
      for (const peer of room) {
        if (peer !== ws) send(peer, { type: 'peer_joined', room: code, peerCount: room.size });
      }
      return;
    }

    if ((msg.type === 'hit' || msg.type === 'respawn') && ws.roomCode) {
      const room = rooms.get(ws.roomCode);
      if (!room) return;
      for (const peer of room) {
        if (peer !== ws) send(peer, msg);
      }
    }
  });

  ws.on('close', () => {
    if (ws.roomCode && rooms.has(ws.roomCode)) {
      const room = rooms.get(ws.roomCode);
      room.delete(ws);
      if (room.size === 0) rooms.delete(ws.roomCode);
    }
  });
});

console.log(`AR Shooter Relay listening on ws://0.0.0.0:${PORT}`);
