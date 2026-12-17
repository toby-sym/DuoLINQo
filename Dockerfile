FROM node:24-alpine AS client-build
WORKDIR /src/client
COPY client/package*.json ./
RUN npm ci
COPY client/ ./
COPY src/DuoLINQo.Api/QuestionBank/question-bank.v1.json /src/src/DuoLINQo.Api/QuestionBank/question-bank.v1.json
ARG APP_VERSION
RUN npm run validate:bank && \
    if [ -f release-version.txt ]; then APP_VERSION="$(cat release-version.txt)"; elif [ -z "$APP_VERSION" ]; then APP_VERSION=Development; fi && \
    VITE_APP_VERSION="$APP_VERSION" npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY src/DuoLINQo.Api/DuoLINQo.Api.csproj src/DuoLINQo.Api/
RUN dotnet restore src/DuoLINQo.Api/DuoLINQo.Api.csproj
COPY src/DuoLINQo.Api/ src/DuoLINQo.Api/
RUN dotnet publish src/DuoLINQo.Api/DuoLINQo.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api-build /app ./
COPY --from=client-build /src/client/dist ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "DuoLINQo.Api.dll"]
