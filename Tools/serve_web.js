// Роздає зібрану для браузера гру в домашній мережі, щоб відкрити її на телефоні:
// node Tools/serve_web.js [папка] [порт]
const fs = require("fs");
const http = require("http");
const os = require("os");
const path = require("path");

const root = path.resolve(process.argv[2] || path.join(__dirname, "..", "Builds", "Web"));
const port = Number(process.argv[3] || 8080);

const types = {
    ".html": "text/html; charset=utf-8",
    ".js": "text/javascript",
    ".css": "text/css",
    ".wasm": "application/wasm",
    ".json": "application/json",
    ".png": "image/png",
    ".ico": "image/x-icon"
};

const server = http.createServer((request, response) => {
    let file;
    try {
        file = path.join(root, decodeURIComponent(new URL(request.url, "http://localhost").pathname));
    } catch {
        response.writeHead(400).end();
        return;
    }
    if (file.endsWith(path.sep)) file += "index.html";
    // Нічого поза папкою гри не віддаємо
    if (!file.startsWith(root + path.sep)) {
        response.writeHead(403).end();
        return;
    }

    fs.stat(file, (error, info) => {
        if (error || !info.isFile()) {
            response.writeHead(404).end("Not found");
            return;
        }
        // Після нової збірки телефон має взяти нові файли, а не старі з кешу
        const headers = { "Content-Length": info.size, "Cache-Control": "no-cache" };
        let name = file;
        if (name.endsWith(".gz")) {
            headers["Content-Encoding"] = "gzip";
            name = name.slice(0, -3);
        }
        headers["Content-Type"] = types[path.extname(name)] || "application/octet-stream";
        response.writeHead(200, headers);
        if (request.method === "HEAD") response.end();
        else fs.createReadStream(file).on("error", () => response.destroy()).pipe(response);
    });
});

server.on("error", error => {
    console.error(error.code === "EADDRINUSE" ? `Port ${port} is busy, try another one` : error.message);
    process.exit(1);
});

server.listen(port, () => {
    console.log(`Folder: ${root}`);
    console.log(`This computer: http://localhost:${port}`);
    for (const [name, addresses] of Object.entries(os.networkInterfaces()))
        for (const address of addresses)
            if (address.family === "IPv4" && !address.internal)
                console.log(`Phone: http://${address.address}:${port}  (${name})`);
});
