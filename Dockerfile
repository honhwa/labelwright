FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
ARG TARGETARCH
RUN apk add --no-cache clang build-base zlib-dev
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Labelwright/ src/Labelwright/
COPY src/Labelwright.Server/ src/Labelwright.Server/
RUN case "$TARGETARCH" in \
      arm64) RID=linux-musl-arm64 ;; \
      *) RID=linux-musl-x64 ;; \
    esac \
    && dotnet publish src/Labelwright.Server/Labelwright.Server.csproj -c Release -r "$RID" -o /out \
    && rm -f /out/*.pdb /out/*.dbg

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-alpine AS final
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcConcurrent=0 \
    DOTNET_TieredCompilation=1
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
ENTRYPOINT ["./server"]
