FROM node:24-alpine
WORKDIR /carteiro
COPY package.json regras.js fio.js servidor.js ./
COPY pagina ./pagina
USER node
EXPOSE 8790
CMD ["node", "servidor.js", "--ouvir", "0.0.0.0", "--pagina", "pagina", "--atras-de-proxy"]
