# Guide of the validation of a theme, served by the validation environment alone
# (choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md). Never published: built on the machine
# of the validation, like the images of the pull request.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
ARG TARGETARCH
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/Bdtheque.ValidationGuide/Bdtheque.ValidationGuide.csproj src/Bdtheque.ValidationGuide/
RUN dotnet restore src/Bdtheque.ValidationGuide/Bdtheque.ValidationGuide.csproj -a $TARGETARCH

# The catalogue of the themes of the frontend, which the guide compiles as it is (Bdtheque.ValidationGuide.csproj).
COPY src/Bdtheque.Frontend/Theming/Theme.cs src/Bdtheque.Frontend/Theming/ThemeCatalog.cs src/Bdtheque.Frontend/Theming/
COPY src/Bdtheque.ValidationGuide/ src/Bdtheque.ValidationGuide/
RUN dotnet publish src/Bdtheque.ValidationGuide/Bdtheque.ValidationGuide.csproj \
        -c Release -a $TARGETARCH --self-contained false --no-restore -p:DebugType=none -o /app

# The runtime image of `api`, already on the machine: no other base image to pull nor to keep up to date.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-resolute-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Bdtheque.ValidationGuide.dll"]
