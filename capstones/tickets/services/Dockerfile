FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG SERVICE
WORKDIR /src
COPY $SERVICE/$SERVICE.csproj $SERVICE/
RUN dotnet restore $SERVICE
COPY $SERVICE $SERVICE
RUN dotnet publish $SERVICE -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG SERVICE
ENV APP=$SERVICE.dll
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet $APP"]
