FROM node:24-alpine AS build
WORKDIR /workspace/angular
COPY angular/package.json angular/yarn.lock ./
RUN yarn install --frozen-lockfile
COPY angular/ ./
COPY src/LosTresMosqueteros.Domain.Shared/Localization/LosTresMosqueteros/ /workspace/src/LosTresMosqueteros.Domain.Shared/Localization/LosTresMosqueteros/
RUN yarn build:prod

FROM nginx:alpine
COPY angular/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /workspace/angular/dist/LosTresMosqueteros/browser/ /usr/share/nginx/html/
